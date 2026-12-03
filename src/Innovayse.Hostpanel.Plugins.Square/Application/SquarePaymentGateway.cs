using System.Net;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Application;

/// <summary>
/// Square payment gateway plugin. A payment is a Square payment link the payer completes on Square's own hosted
/// checkout page; the gateway order id is the id of the order Square creates for the link. The plugin reads the order
/// and its payment when the host asks for the status, and refunds the payment on request. An order that is still open
/// with nothing paid can be cancelled, so an old link no longer pays an invoice that was cancelled, and the check
/// behind the Test Connection button reads the location of the settings. Settlement is the host's reading of
/// <see cref="GetStatusAsync(string, CancellationToken)"/>, which always reads Square's own state; the one callback
/// route is a verified webhook that only asks the host to read an order sooner, see <see cref="SquareWebhookEndpoint"/>.
/// Configured from the admin Integrations page through the <c>integration:square:*</c> settings.
/// </summary>
public sealed class SquarePaymentGateway : PaymentGatewayBase, IPaymentCancelPlugin, IPluginStatus, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "square";

    /// <summary>The raw status reported for a payment Square took back through a dispute.</summary>
    private const string DisputedStatus = "DISPUTED";

    /// <summary>
    /// The most pages of disputes read for one payment. A location with more disputes than this many pages holds is
    /// not read to the end, and the payment then stays paid.
    /// </summary>
    private const int MaxDisputePages = 20;

    /// <summary>The currency used until an administrator picks another.</summary>
    private const string DefaultCurrency = "USD";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<SquarePaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Square.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the timeout of every call to Square runs on.</summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the gateway on the system clock; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public SquarePaymentGateway(
        IConfiguration configuration,
        ILogger<SquarePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and clock. Internal on purpose, so the activator
    /// only ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Square calls.</param>
    /// <param name="time">The clock the timeout of every call to Square runs on.</param>
    internal SquarePaymentGateway(
        IConfiguration configuration,
        ILogger<SquarePaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">
    /// The order number is blank, or the return URL is not an absolute https address.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="SquareRefusalException">A setting of the mode is missing or not understood.</exception>
    /// <exception cref="SquareApiException">
    /// Square refused the call, could not be reached, named a checkout page that is not its own, or named no order.
    /// </exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.OrderNumber);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var mode = ConfiguredMode();
        var currency = ConfiguredCurrency();
        var locationId = ConfiguredLocationId(mode);
        var supportEmail = ConfiguredSupportEmail();
        var methods = ConfiguredAcceptedMethods();
        var buyerEmail = SquareBuyerEmails.Normalize(instruction.PayerEmail);
        var lines = SquareOrderLines.For(
            instruction.Lines,
            string.IsNullOrWhiteSpace(instruction.Description) ? instruction.OrderNumber : instruction.Description,
            instruction.AmountMinor);
        var client = CreateClient(mode);
        var key = SquareRequestIds.ForPaymentLink(
            instruction.OrderNumber,
            instruction.AmountMinor,
            currency.Alpha,
            locationId,
            instruction.ReturnUrl,
            instruction.Description,
            buyerEmail,
            supportEmail,
            lines,
            methods);
        var link = await client.CreatePaymentLinkAsync(
            instruction, currency, locationId, lines, buyerEmail, supportEmail, methods, key, ct);

        if (string.IsNullOrEmpty(link.OrderId))
        {
            throw new SquareApiException(SquareOperations.CreatePaymentLink, SquareFailureKind.MissingOrderId);
        }

        // The payer is sent to whatever address Square names; only a Square address of this mode may reach the host.
        if (link.Url is null || !SquareHosts.IsSquareHttpsUrl(link.Url, mode))
        {
            throw new SquareApiException(SquareOperations.CreatePaymentLink, SquareFailureKind.ForeignAddress);
        }

        return new PaymentSession(link.OrderId, link.Url);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A paid order is also looked up among the disputes of the location: a payment whose dispute was lost or accepted
    /// is answered <see cref="GatewayPaymentState.Reversed"/>, because Square took the money back. A token without the
    /// permission to read disputes cannot tell, so the payment stays paid and a warning says why.
    /// </remarks>
    /// <exception cref="SquareRefusalException">
    /// Square does not know the order in this mode, but does in the other mode, or a setting of the mode is missing.
    /// </exception>
    /// <exception cref="SquareApiException">
    /// Square refused the call, or the look in the other mode, for a reason other than a missing order, or Square could
    /// not be reached.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var mode = ConfiguredMode();
        var client = CreateClient(mode);
        SquareOrder order;
        try
        {
            order = await client.GetOrderAsync(gatewayOrderId, ct);
        }
        catch (SquareApiException ex) when (ex.IsNotFound)
        {
            await ThrowWhenInTheOtherModeAsync(mode, gatewayOrderId, ct);

            // A 404 is also what a rotated or wrong token answers for an order it cannot see, and the host cannot undo
            // a decline. So the payment stays pending, which only asks again, and the warning says why.
            _logger.LogWarning("Square does not know the order in {Mode} mode, so the payment stays pending", mode);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, ex.Code);
        }

        var settlement = await ReadSettlementAsync(client, order, gatewayOrderId, ct);
        var status = SquarePaymentStatusMapper.Map(order, settlement, gatewayOrderId, _logger);
        if (status.State == GatewayPaymentState.Paid
            && settlement is not null
            && await WasTakenBackAsync(client, ConfiguredLocationId(mode), settlement, ct))
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Reversed, null, DisputedStatus);
        }

        return status;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The one callback route is the webhook of Square. The notification is verified against the signature key and the
    /// notification URL of the configured mode and only asks the host to read the order it names, see
    /// <see cref="SquareWebhookEndpoint"/>.
    /// </remarks>
    /// <exception cref="SquareRefusalException">The <c>mode</c> setting is not understood.</exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var mode = ConfiguredMode();
        var signatureKey = GetConfig(SquareConfigKeys.WebhookSignatureKey(mode))?.Trim();
        var notificationUrl = GetConfig(SquareConfigKeys.WebhookNotificationUrl(mode))?.Trim();
        return await new SquareWebhookEndpoint(new SquareWebhookReader(), signatureKey, notificationUrl, () => CreateClient(mode), _logger)
            .HandleAsync(call, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the Test Connection button: it reads the location of the settings with the saved token. A
    /// token Square rejects, a location it does not know or that is not active, and a currency setting that differs
    /// from the currency of the location are unavailable, because each stops every payment; a location that cannot take
    /// cards is degraded. A setting that is missing or wrong is unavailable too. The detail names the mode and the
    /// setting, never the token or a body.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        SquareMode mode;
        SquareCurrency currency;
        string locationId;
        ISquareApi client;
        try
        {
            mode = ConfiguredMode();
            currency = ConfiguredCurrency();
            locationId = ConfiguredLocationId(mode);
            client = CreateClient(mode);
            _ = ConfiguredSupportEmail();
            _ = ConfiguredAcceptedMethods();
        }
        catch (SquareRefusalException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        SquareLocation location;
        try
        {
            location = await client.GetLocationAsync(locationId, ct);
        }
        catch (SquareApiException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"Square rejected the access token for the {SquareModes.Name(mode)} mode.");
        }
        catch (SquareApiException ex) when (ex.IsNotFound)
        {
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"Square does not know the location of the {SquareModes.Name(mode)} mode.");
        }
        catch (SquareApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"Square could not be asked: {ex.Message}");
        }

        return ReportOf(location, locationId, currency, mode);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Cancels the order of the payment link, so a link that was never paid cannot pay an invoice that was cancelled or
    /// paid another way (a link does not expire by itself). Only an unpaid order, open or still a draft, with nothing paid on it is cancelled; an
    /// order that was paid, or is of a state the plugin does not know, is not cancellable, and the money, if any, goes
    /// back through a refund. A repeat answers <see cref="PaymentCancelOutcome.AlreadyCancelled"/>.
    /// </remarks>
    /// <exception cref="SquareRefusalException">
    /// A setting of the mode is missing, the order exists in the other mode, or Square did not cancel the order.
    /// </exception>
    /// <exception cref="SquareApiException">Square refused a call or could not be reached.</exception>
    public async Task<PaymentCancelResult> CancelPaymentAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var mode = ConfiguredMode();
        var locationId = ConfiguredLocationId(mode);
        var client = CreateClient(mode);
        SquareOrder order;
        try
        {
            order = await client.GetOrderAsync(gatewayOrderId, ct);
        }
        catch (SquareApiException ex) when (ex.IsNotFound)
        {
            await ThrowWhenInTheOtherModeAsync(mode, gatewayOrderId, ct);
            return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
        }

        if (!order.IsFor(gatewayOrderId))
        {
            return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, null);
        }

        if (order.Kind == SquareOrderState.Canceled)
        {
            return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, order.Id);
        }

        if (order.CancellableVersion() is not { } version)
        {
            return new PaymentCancelResult(PaymentCancelOutcome.NotCancellable, order.Id);
        }

        var cancelled = await client.CancelOrderAsync(
            gatewayOrderId, version, locationId, SquareRequestIds.ForCancel(gatewayOrderId, version), ct);
        if (!cancelled.IsFor(gatewayOrderId) || cancelled.Kind != SquareOrderState.Canceled)
        {
            throw new SquareRefusalException(SquareRefusalKind.CancelNotAccepted);
        }

        return new PaymentCancelResult(PaymentCancelOutcome.Cancelled, order.Id);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The payment is the one the host names in <see cref="RefundInstruction.TransactionId"/> when it holds one, else
    /// the one the order names. The host's <see cref="RefundInstruction.RefundId"/> is the idempotency key of the
    /// refund and is also kept as its reason. As Square forgets a key after a while, the refunded total of the payment
    /// is read first: when it already covers <see cref="RefundInstruction.AlreadyRefundedMinor"/> plus the amount, the
    /// refund happened earlier, nothing is sent and the id of the refund made for that refund id is answered. A total
    /// that cannot be read, or an earlier refund that cannot be found, throws and nothing is sent.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The order id or the refund id is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is not above zero or the earlier total is negative.
    /// </exception>
    /// <exception cref="SquareRefusalException">
    /// The order is not proven paid, it was paid with several payments, the refunded total cannot be read, a refund the
    /// total covers cannot be found, or Square did not accept the refund or answered it without an id.
    /// </exception>
    /// <exception cref="SquareApiException">
    /// Square refused a call or could not be reached.
    /// </exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);

        var client = CreateClient(ConfiguredMode());
        var settlement = await ReadRefundableSettlementAsync(client, instruction, ct)
            ?? throw new SquareRefusalException(SquareRefusalKind.OrderNotPaid);

        // Several payments have no single refund to send, and the total refunded would be read against the wrong one.
        if (!settlement.IsSinglePayment)
        {
            throw new SquareRefusalException(SquareRefusalKind.RefundNeedsOnePayment);
        }

        var refundedMinor = settlement.RefundedMinor
            ?? throw new SquareRefusalException(SquareRefusalKind.RefundedTotalUnreadable);

        // Both figures are not negative, so the subtraction cannot overflow.
        if (refundedMinor - instruction.AlreadyRefundedMinor >= instruction.AmountMinor)
        {
            var earlier = await FindRefundAsync(client, settlement, instruction.RefundId, ct)
                ?? throw new SquareRefusalException(SquareRefusalKind.RefundNotFound);
            _logger.LogInformation(
                "Square refund {RefundId} of payment {PaymentId} skipped: {RefundedMinor} refunded covers "
                + "{AlreadyRefundedMinor} before plus {AmountMinor}, answered refund {SquareRefundId}",
                instruction.RefundId,
                settlement.PaymentId,
                refundedMinor,
                instruction.AlreadyRefundedMinor,
                instruction.AmountMinor,
                earlier);
            return earlier;
        }

        var refund = await client.CreateRefundAsync(
            settlement.PaymentId,
            settlement.Currency,
            instruction.AmountMinor,
            instruction.RefundId,
            SquareRequestIds.ForRefund(instruction.RefundId),
            ct);
        if (!refund.IsAccepted())
        {
            _logger.LogWarning(
                "Square refund of payment {PaymentId} ended with status {Status}", settlement.PaymentId, refund.Kind);
            throw new SquareRefusalException(
                SquareRefusalKind.RefundNotAccepted, settlement.PaymentId, refund.Kind.ToString());
        }

        if (string.IsNullOrEmpty(refund.Id))
        {
            _logger.LogWarning(
                "Square refund of payment {PaymentId} was accepted without a refund id", settlement.PaymentId);
            throw new SquareRefusalException(SquareRefusalKind.RefundWithoutId, settlement.PaymentId);
        }

        return refund.Id;
    }

    /// <summary>Judges the location of the settings against what the settings say.</summary>
    /// <param name="location">The location as Square reports it.</param>
    /// <param name="locationId">The location id of the settings.</param>
    /// <param name="currency">The currency of the settings.</param>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <returns>
    /// Unavailable for a location that is not the one asked for, is not active or charges in another currency than the
    /// settings; degraded for one that cannot take card payments; healthy otherwise.
    /// </returns>
    private static PluginStatusReport ReportOf(
        SquareLocation location, string locationId, SquareCurrency currency, SquareMode mode)
    {
        var name = SquareModes.Name(mode);
        if (!location.IsFor(locationId) || location.Kind != SquareLocationStatus.Active)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"The location of the {name} mode is not active.");
        }

        if (!location.Charges(currency))
        {
            return new PluginStatusReport(
                PluginHealth.Unavailable,
                $"The location of the {name} mode charges in {location.CurrencyCode}, "
                + $"but the currency setting is {currency.Alpha}.");
        }

        return location.TakesCards()
            ? new PluginStatusReport(PluginHealth.Healthy, $"Square accepted the access token for the {name} mode.")
            : new PluginStatusReport(
                PluginHealth.Degraded, $"The location of the {name} mode cannot take card payments.");
    }

    /// <summary>
    /// Reads the payment that settled an order, when the order names one, and builds the proof that it was paid. This
    /// is the one place that decides which payment to read, so a status read and a refund can never differ.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="order">The order as Square reports it.</param>
    /// <param name="requestedId">The order id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The proof, or <see langword="null"/> when the order is not proven paid.</returns>
    /// <exception cref="SquareApiException">Square refused the payment read or could not be reached.</exception>
    private static async Task<SquareSettlement?> ReadSettlementAsync(
        ISquareApi client, SquareOrder order, string requestedId, CancellationToken ct)
    {
        var paymentIds = order.SettlingPaymentIds(requestedId);
        return paymentIds is null ? null : await ReadPaymentsAsync(client, paymentIds, requestedId, ct);
    }

    /// <summary>Reads each named payment, one after the other, and builds the proof from all of them.</summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="paymentIds">The payment ids to read.</param>
    /// <param name="orderId">The order id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The proof, or <see langword="null"/> when any payment does not check out.</returns>
    /// <exception cref="SquareApiException">Square refused a payment read or could not be reached.</exception>
    private static async Task<SquareSettlement?> ReadPaymentsAsync(
        ISquareApi client, IReadOnlyList<string> paymentIds, string orderId, CancellationToken ct)
    {
        var payments = new List<SquarePayment?>(paymentIds.Count);
        foreach (var paymentId in paymentIds)
        {
            payments.Add(await client.GetPaymentAsync(paymentId, ct));
        }

        return SquareSettlement.TryCreateAll(paymentIds, payments, orderId);
    }

    /// <summary>
    /// Tells whether Square took a settled payment back through a dispute: it reads the disputes of the location page by
    /// page and looks for one that names a payment of the settlement and was lost or accepted. A token that may not
    /// read disputes cannot tell, which is not an error of the payment, so it is logged and the payment stays paid.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="locationId">The location whose disputes are read.</param>
    /// <param name="settlement">The proof of payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a payment of the settlement was taken back.</returns>
    /// <exception cref="SquareApiException">Square refused the read for another reason or could not be reached.</exception>
    private async Task<bool> WasTakenBackAsync(
        ISquareApi client, string locationId, SquareSettlement settlement, CancellationToken ct)
    {
        var paymentIds = SquareSettlement.SplitPaymentIds(settlement.PaymentId);
        string? cursor = null;
        for (var page = 0; page < MaxDisputePages; page++)
        {
            SquareDisputePage disputes;
            try
            {
                disputes = await client.ListDisputesAsync(locationId, cursor, ct);
            }
            catch (SquareApiException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogWarning("Square refused to list disputes, so a charge-back cannot be seen for the payment");
                return false;
            }

            if (disputes.Disputes.Any(d => paymentIds.Any(d.TookBack)))
            {
                return true;
            }

            if (disputes.Cursor is null)
            {
                return false;
            }

            cursor = disputes.Cursor;
        }

        _logger.LogWarning("The disputes of the location run over {Pages} pages, so they were not read to the end", MaxDisputePages);
        return false;
    }

    /// <summary>
    /// Builds the proof of payment a refund rests on. When the host passes the payment id this plugin reported as the
    /// transaction, only that payment is read, and it counts only when it settles the order of the instruction, so a
    /// wrong id can never refund another order. Without it the order is read first and names the payment, as the status
    /// read does.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="instruction">The refund instruction.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The proof, or <see langword="null"/> when the order is not proven paid.</returns>
    /// <exception cref="SquareApiException">Square refused a read or could not be reached.</exception>
    private static async Task<SquareSettlement?> ReadRefundableSettlementAsync(
        ISquareApi client, RefundInstruction instruction, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(instruction.TransactionId))
        {
            var order = await client.GetOrderAsync(instruction.GatewayOrderId, ct);
            return await ReadSettlementAsync(client, order, instruction.GatewayOrderId, ct);
        }

        return await ReadPaymentsAsync(
            client, SquareSettlement.SplitPaymentIds(instruction.TransactionId), instruction.GatewayOrderId, ct);
    }

    /// <summary>
    /// Finds the refund that was made for a host refund id among the refunds of a payment, by reading each of them and
    /// comparing the reason it carries.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="settlement">The proof of payment, which lists the refunds made against the payment.</param>
    /// <param name="hostRefundId">The host's refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Square refund id, or <see langword="null"/> when no accepted refund carries that reason.</returns>
    /// <exception cref="SquareApiException">Square refused a refund read or could not be reached.</exception>
    private static async Task<string?> FindRefundAsync(
        ISquareApi client, SquareSettlement settlement, string hostRefundId, CancellationToken ct)
    {
        foreach (var refundId in settlement.RefundIds)
        {
            if (string.IsNullOrEmpty(refundId))
            {
                continue;
            }

            var refund = await client.GetRefundAsync(refundId, ct);
            if (refund.IsFor(refundId, hostRefundId))
            {
                return refund.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// Called when Square does not know an order in the current mode. If the access token of the other mode is saved
    /// and Square knows the order there, the order was made in the other mode, which is a setup mistake the
    /// administrator must see, not a payment that never completed. Only a missing order in the other mode counts as
    /// "not there"; any other answer (a refused token, a rate limit, an outage, a timeout) is raised, since the
    /// question was not answered.
    /// </summary>
    /// <param name="mode">The current mode.</param>
    /// <param name="orderId">The Square order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the check is done.</returns>
    /// <exception cref="SquareRefusalException">The order exists in the other mode.</exception>
    /// <exception cref="SquareApiException">
    /// Square refused the look in the other mode for a reason other than a missing order, or could not be reached.
    /// </exception>
    private async Task ThrowWhenInTheOtherModeAsync(SquareMode mode, string orderId, CancellationToken ct)
    {
        var other = SquareModes.Other(mode);
        if (ConfiguredAccessToken(other) is not { } token || !SquareAccessTokens.IsWellFormed(token))
        {
            return;
        }

        try
        {
            await CreateClient(other).GetOrderAsync(orderId, ct);
        }
        catch (SquareApiException ex) when (ex.IsNotFound)
        {
            return;
        }

        throw new SquareRefusalException(
            SquareRefusalKind.ModeMismatch, SquareModes.Name(other), SquareModes.Name(mode));
    }

    /// <summary>
    /// Gets the low-level client for one mode. It holds no state beyond the token, so it is built per call and a
    /// changed setting takes effect at once. This is the only place a client is built.
    /// </summary>
    /// <param name="mode">The mode whose token authorises the calls.</param>
    /// <returns>A configured <see cref="ISquareApi"/>.</returns>
    /// <exception cref="SquareRefusalException">
    /// The token of the mode is missing or is not fit for a header.
    /// </exception>
    private ISquareApi CreateClient(SquareMode mode)
    {
        var settingKey = SquareConfigKeys.AccessToken(mode);
        var token = ConfiguredAccessToken(mode)
            ?? throw new SquareRefusalException(SquareRefusalKind.SettingMissing, settingKey);

        // A malformed token is refused before any call; the message names the setting, never the token.
        if (!SquareAccessTokens.IsWellFormed(token))
        {
            throw new SquareRefusalException(SquareRefusalKind.AccessTokenInvalid, settingKey);
        }

        return new SquareApiClient(_http, mode, token, _logger, _time);
    }

    /// <summary>Reads the access token of a mode, without the spaces a pasted token often carries.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The trimmed token, or <see langword="null"/> when the setting is empty.</returns>
    private string? ConfiguredAccessToken(SquareMode mode)
    {
        var value = GetConfig(SquareConfigKeys.AccessToken(mode))?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>Reads the location id of a mode, without the spaces a pasted id often carries.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The trimmed location id.</returns>
    /// <exception cref="SquareRefusalException">The setting of the mode is empty.</exception>
    private string ConfiguredLocationId(SquareMode mode)
    {
        var settingKey = SquareConfigKeys.LocationId(mode);
        var value = GetConfig(settingKey)?.Trim();
        return string.IsNullOrEmpty(value)
            ? throw new SquareRefusalException(SquareRefusalKind.SettingMissing, settingKey)
            : value;
    }

    /// <summary>
    /// Reads the <c>mode</c> setting through <see cref="SquareModes.FromSetting(string?)"/>, which reads an empty value as the sandbox, so a half-configured plugin moves no real money.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="SquareRefusalException">The setting holds something other than a mode name.</exception>
    private SquareMode ConfiguredMode()
    {
        return SquareModes.FromSetting(GetConfig(SquareConfigKeys.Mode))
            ?? throw new SquareRefusalException(SquareRefusalKind.ModeSettingInvalid, SquareConfigKeys.Mode);
    }

    /// <summary>Reads the address the checkout page shows for questions about a payment.</summary>
    /// <returns>The address, or <see langword="null"/> while the setting is empty.</returns>
    /// <exception cref="SquareRefusalException">The setting holds something that is not an e-mail address.</exception>
    private string? ConfiguredSupportEmail()
    {
        var saved = GetConfig(SquareConfigKeys.MerchantSupportEmail);
        if (string.IsNullOrWhiteSpace(saved))
        {
            return null;
        }

        return SquareBuyerEmails.Normalize(saved)
            ?? throw new SquareRefusalException(
                SquareRefusalKind.EmailSettingInvalid, SquareConfigKeys.MerchantSupportEmail);
    }

    /// <summary>Reads the wallet method settings; each one that is empty stays unset and is not sent to Square.</summary>
    /// <returns>The choices.</returns>
    /// <exception cref="SquareRefusalException">A setting holds something other than true or false.</exception>
    private SquareAcceptedMethods ConfiguredAcceptedMethods()
    {
        return new SquareAcceptedMethods(
            ConfiguredFlag(SquareConfigKeys.AcceptApplePay),
            ConfiguredFlag(SquareConfigKeys.AcceptGooglePay),
            ConfiguredFlag(SquareConfigKeys.AcceptCashAppPay),
            ConfiguredFlag(SquareConfigKeys.AcceptAfterpayClearpay));
    }

    /// <summary>Reads one true or false setting.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The choice, or <see langword="null"/> while the setting is empty.</returns>
    /// <exception cref="SquareRefusalException">The setting holds something other than true or false.</exception>
    private bool? ConfiguredFlag(string key)
    {
        return SquareAcceptedMethods.TryParseFlag(GetConfig(key), out var value)
            ? value
            : throw new SquareRefusalException(SquareRefusalKind.FlagSettingInvalid, key);
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to US dollars.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="SquareRefusalException">
    /// The setting names a currency the plugin does not charge in.
    /// </exception>
    private SquareCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(SquareConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return SquareCurrencies.FromAlpha(alpha)
            ?? throw new SquareRefusalException(SquareRefusalKind.UnsupportedCurrency, alpha);
    }
}
