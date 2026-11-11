using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Application;

/// <summary>
/// Square payment gateway plugin. A payment is a Square payment link the payer completes on Square's own hosted checkout
/// page; the gateway order id is the id of the order Square creates for the link. The plugin reads the order and its
/// payment when the host asks for the status, and refunds the payment on request. It has no webhook: settlement is the
/// host's polling of <see cref="GetStatusAsync"/>, which always reads Square's own state. Configured from the admin
/// Integrations page through the <c>integration:square:*</c> settings.
/// </summary>
public sealed class SquarePaymentGateway : PaymentGatewayBase, IPaymentPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "square";

    /// <summary>The currency used until an administrator picks another.</summary>
    private const string DefaultCurrency = "USD";

    /// <summary>The <c>mode</c> setting value that selects the sandbox.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects production.</summary>
    private const string ProductionModeName = "production";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<SquarePaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Square.</summary>
    private readonly HttpClient _http;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public SquarePaymentGateway(
        IConfiguration configuration,
        ILogger<SquarePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId))
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client. Internal on purpose, so the activator only ever
    /// sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Square calls.</param>
    internal SquarePaymentGateway(
        IConfiguration configuration,
        ILogger<SquarePaymentGateway> logger,
        HttpClient httpClient)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">The order number is blank, or the return URL is not an absolute https address.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="InvalidOperationException">A setting of the mode is missing or not understood.</exception>
    /// <exception cref="SquareApiException">Square refused the call, could not be reached, or named a checkout page that is not Square's own.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.OrderNumber);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri) || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var mode = ConfiguredMode();
        var currency = ConfiguredCurrency();
        var locationId = ConfiguredLocationId(mode);
        var client = CreateClient(mode);
        var key = SquareRequestIds.ForPaymentLink(
            instruction.OrderNumber, instruction.AmountMinor, currency.Alpha, locationId, instruction.ReturnUrl, instruction.Description);
        var link = await client.CreatePaymentLinkAsync(instruction, currency, locationId, key, ct);

        // The payer is sent to whatever address Square names; only a Square address of this mode may be handed to the host.
        if (string.IsNullOrEmpty(link.OrderId) || link.Url is null || !SquareHosts.IsSquareHttpsUrl(link.Url, mode))
        {
            throw new SquareApiException("create payment link", null, null);
        }

        return new PaymentSession(link.OrderId, link.Url);
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">Square does not know the order in this mode, but does in the other mode, or a setting of the mode is missing.</exception>
    /// <exception cref="SquareApiException">Square refused the call, or the look in the other mode, for a reason other than a missing order, or could not be reached.</exception>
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

            // The order is unknown to Square: treated as declined, like a payment that never completed.
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, ex.Code);
        }

        var settlement = await ReadSettlementAsync(client, order, gatewayOrderId, ct);
        return SquarePaymentStatusMapper.Map(order, settlement, gatewayOrderId, _logger);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so every call gets a fresh idempotency key and the refunded total is not
    /// consulted: two refunds of the same amount are both legitimate. The host calls
    /// <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public async Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return await RefundCoreAsync(gatewayOrderId, amountMinor, null, 0, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The host's <see cref="RefundInstruction.RefundId"/> is the idempotency key of the refund. As Square forgets a key
    /// after a while, the refunded total of the payment is read first: when it already covers
    /// <see cref="RefundInstruction.AlreadyRefundedMinor"/> plus the amount, the refund happened earlier and nothing is
    /// sent. A total that cannot be read throws and nothing is sent.
    /// </remarks>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // A blank id would protect nothing, so it is refused before any call.
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        return await RefundCoreAsync(
            instruction.GatewayOrderId, instruction.AmountMinor, instruction.RefundId, instruction.AlreadyRefundedMinor, ct);
    }

    /// <summary>Refunds a paid order.</summary>
    /// <param name="gatewayOrderId">The Square order id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="hostRefundId">The host's stable refund id, or <see langword="null"/> when the caller has none.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before this refund; ignored without a refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Square refund id, or the payment id when the refund was found to have happened already.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">The order is not proven paid, or the refunded total of the payment cannot be read.</exception>
    /// <exception cref="SquareApiException">Square refused a call or could not be reached, or the refund did not happen.</exception>
    private async Task<string> RefundCoreAsync(
        string gatewayOrderId, long amountMinor, string? hostRefundId, long alreadyRefundedMinor, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);

        var client = CreateClient(ConfiguredMode());
        var order = await client.GetOrderAsync(gatewayOrderId, ct);
        var settlement = await ReadSettlementAsync(client, order, gatewayOrderId, ct)
            ?? throw new InvalidOperationException("Square: the order is not proven paid, so it cannot be refunded.");

        if (hostRefundId is not null)
        {
            var refundedMinor = settlement.RefundedMinor
                ?? throw new InvalidOperationException("Square: the refunded total of the payment cannot be read, so the refund is not sent.");

            // Both figures are not negative, so the subtraction cannot overflow.
            if (refundedMinor - alreadyRefundedMinor >= amountMinor)
            {
                _logger.LogInformation(
                    "Square refund {RefundId} of payment {PaymentId} skipped: {RefundedMinor} refunded covers {AlreadyRefundedMinor} before plus {AmountMinor}",
                    hostRefundId,
                    settlement.PaymentId,
                    refundedMinor,
                    alreadyRefundedMinor,
                    amountMinor);
                return settlement.PaymentId;
            }
        }

        var key = hostRefundId is null ? SquareRequestIds.ForRefund() : SquareRequestIds.ForRefund(hostRefundId);
        var refund = await client.CreateRefundAsync(settlement.PaymentId, settlement.Currency, amountMinor, key, ct);
        if (string.IsNullOrEmpty(refund.Id) || !refund.IsAccepted())
        {
            _logger.LogWarning("Square refund of payment {PaymentId} ended with status {Status}", settlement.PaymentId, refund.Kind);
            throw new SquareApiException("create refund", null, refund.Kind.ToString());
        }

        return refund.Id;
    }

    /// <summary>
    /// Reads the payment that settled an order, when the order names one, and builds the proof that it was paid. This is
    /// the one place that decides which payment to read, so a status read and a refund can never differ.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="order">The order as Square reports it.</param>
    /// <param name="requestedId">The order id the host asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The proof, or <see langword="null"/> when the order is not proven paid.</returns>
    /// <exception cref="SquareApiException">Square refused the payment read or could not be reached.</exception>
    private static async Task<SquareSettlement?> ReadSettlementAsync(ISquareApi client, SquareOrder order, string requestedId, CancellationToken ct)
    {
        var paymentId = order.SettlingPaymentId(requestedId);
        var payment = paymentId is null ? null : await client.GetPaymentAsync(paymentId, ct);
        return SquareSettlement.TryCreate(order, payment, requestedId);
    }

    /// <summary>
    /// Called when Square does not know an order in the current mode. If the access token of the other mode is saved and
    /// Square knows the order there, the order was made in the other mode, which is a setup mistake the administrator must
    /// see, not a payment that never completed. Only a missing order in the other mode counts as "not there"; any other
    /// answer (a refused token, a rate limit, an outage, a timeout) is raised, since the question was not answered.
    /// </summary>
    /// <param name="mode">The current mode.</param>
    /// <param name="orderId">The Square order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the check is done.</returns>
    /// <exception cref="InvalidOperationException">The order exists in the other mode.</exception>
    /// <exception cref="SquareApiException">Square refused the look in the other mode for a reason other than a missing order, or could not be reached.</exception>
    private async Task ThrowWhenInTheOtherModeAsync(SquareMode mode, string orderId, CancellationToken ct)
    {
        var other = mode == SquareMode.Sandbox ? SquareMode.Production : SquareMode.Sandbox;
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

        throw new InvalidOperationException(
            $"Square: the order exists in {ModeName(other)} mode, but the plugin is set to {ModeName(mode)} mode. Set the 'mode' setting to match the order.");
    }

    /// <summary>
    /// Gets the low-level client for one mode. It holds no state beyond the token, so it is built per call and a changed
    /// setting takes effect at once. This is the only place a client is built.
    /// </summary>
    /// <param name="mode">The mode whose token authorises the calls.</param>
    /// <returns>A configured <see cref="ISquareApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The token of the mode is missing or is not something a header can carry.</exception>
    private ISquareApi CreateClient(SquareMode mode)
    {
        var settingKey = SquareConfigKeys.AccessToken(mode);
        var token = ConfiguredAccessToken(mode)
            ?? throw new InvalidOperationException($"Square: '{settingKey}' setting is required.");

        // A malformed token is refused before any call; the message names the setting, never the token.
        if (!SquareAccessTokens.IsWellFormed(token))
        {
            throw new InvalidOperationException($"Square: the '{settingKey}' setting is not a valid access token.");
        }

        return new SquareApiClient(_http, mode, token, _logger);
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
    /// <exception cref="InvalidOperationException">The setting of the mode is empty.</exception>
    private string ConfiguredLocationId(SquareMode mode)
    {
        var settingKey = SquareConfigKeys.LocationId(mode);
        var value = GetConfig(settingKey)?.Trim();
        return string.IsNullOrEmpty(value)
            ? throw new InvalidOperationException($"Square: '{settingKey}' setting is required.")
            : value;
    }

    /// <summary>Gets the name of a mode as the <c>mode</c> setting writes it.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The name.</returns>
    private static string ModeName(SquareMode mode)
    {
        return mode == SquareMode.Sandbox ? SandboxModeName : ProductionModeName;
    }

    /// <summary>Reads the <c>mode</c> setting; an empty one means the sandbox, so a half-configured plugin moves no real money.</summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something other than <c>sandbox</c> or <c>production</c>.</exception>
    private SquareMode ConfiguredMode()
    {
        var raw = GetConfig(SquareConfigKeys.Mode)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return SquareMode.Sandbox;
        }

        return raw.ToLowerInvariant() switch
        {
            SandboxModeName => SquareMode.Sandbox,
            ProductionModeName => SquareMode.Production,
            _ => throw new InvalidOperationException($"Square: the 'mode' setting must be '{SandboxModeName}' or '{ProductionModeName}'."),
        };
    }

    /// <summary>Reads the <c>currency</c> setting, defaulting to US dollars.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">The setting names a currency the plugin does not charge in.</exception>
    private SquareCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(SquareConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return SquareCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Square: '{alpha}' is not a currency this plugin charges in.");
    }
}
