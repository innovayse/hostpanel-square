using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Application;

/// <summary>
/// Answers the webhook Square calls when an order or a payment changes. A notification is a hint, never proof: the
/// endpoint marks nothing paid, it only asks the host to read the order from Square now (the host then calls the status
/// read of the plugin), so a payer who finished is seen at once instead of at the next scheduled read. A notification is
/// accepted only when its signature matches the signature key and notification URL of the subscription; every other
/// notification is refused before its body is read.
/// </summary>
internal sealed class SquareWebhookEndpoint
{
    /// <summary>The media type of the plain sentence an answer carries.</summary>
    private const string TextContentType = "text/plain; charset=utf-8";

    /// <summary>The status of a signature that does not match; Square may deliver again, which is refused again.</summary>
    private const int InvalidSignatureStatus = 403;

    /// <summary>The status answered while the webhook is not set up, so Square delivers again once it is.</summary>
    private const int UnavailableStatus = 503;

    /// <summary>The status of a notification whose body is not a webhook body.</summary>
    private const int BadRequestStatus = 400;

    /// <summary>The status of an accepted notification.</summary>
    private const int AcceptedStatus = 200;

    /// <summary>Reads the body of a notification.</summary>
    private readonly ISquareWebhookReader _reader;

    /// <summary>The signature key of the subscription of the configured mode, or <see langword="null"/> when none is set.</summary>
    private readonly string? _signatureKey;

    /// <summary>The notification URL of the subscription of the configured mode, or <see langword="null"/> when none is set.</summary>
    private readonly string? _notificationUrl;

    /// <summary>Builds the client that resolves the order of a disputed payment.</summary>
    private readonly Func<ISquareApi> _clientFactory;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="reader">Reads the body of a notification.</param>
    /// <param name="signatureKey">The signature key of the configured mode, or <see langword="null"/> when none is set.</param>
    /// <param name="notificationUrl">
    /// The notification URL of the subscription of the configured mode, or <see langword="null"/> when none is set.
    /// </param>
    /// <param name="clientFactory">
    /// Builds the client that asks Square which order a disputed payment settles; called only for a dispute event, and
    /// throws a refusal when the access token of the mode is not set.
    /// </param>
    /// <param name="logger">Structured logger.</param>
    public SquareWebhookEndpoint(
        ISquareWebhookReader reader,
        string? signatureKey,
        string? notificationUrl,
        Func<ISquareApi> clientFactory,
        ILogger logger)
    {
        _reader = reader;
        _signatureKey = signatureKey;
        _notificationUrl = notificationUrl;
        _clientFactory = clientFactory;
        _logger = logger;
    }

    /// <summary>Answers one notification.</summary>
    /// <param name="call">The callback the host forwarded.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 for an accepted notification, whether or not it asked for a read, 400 for a body that is not a notification,
    /// 403 for a signature that is missing or does not match, and 503 while the signature key or the notification URL
    /// is not saved.
    /// </returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_signatureKey) || string.IsNullOrEmpty(_notificationUrl))
        {
            // Nothing can be verified, so nothing is accepted; 503 makes Square deliver again once both are saved.
            _logger.LogWarning(
                "A Square webhook arrived but no signature key or notification URL is set for the configured mode");
            return Answer(UnavailableStatus, "The webhook is not set up.");
        }

        if (!SquareWebhookSignature.Matches(_notificationUrl, call.Body.Span, SignatureOf(call), _signatureKey))
        {
            _logger.LogWarning("A Square webhook arrived with a signature that does not match, so it was refused");
            return Answer(InvalidSignatureStatus, "The signature does not match.");
        }

        var webhookEvent = _reader.Read(call.Body.Span);
        if (webhookEvent is null)
        {
            return Answer(BadRequestStatus, "The body is not a webhook notification.");
        }

        var orderId = webhookEvent.OrderToRead;
        if (orderId is null && webhookEvent.PaymentToResolve is { } paymentId)
        {
            try
            {
                orderId = (await _clientFactory().GetPaymentAsync(paymentId, ct)).OrderId;
            }
            catch (Exception ex) when (ex is SquareApiException or SquareRefusalException)
            {
                // 503 makes Square deliver the dispute again; the failure kind is logged, never a body.
                _logger.LogWarning("The order of a disputed payment could not be read: {Reason}", ex.GetType().Name);
                return Answer(UnavailableStatus, "The disputed payment could not be read.");
            }
        }

        if (!string.IsNullOrWhiteSpace(orderId))
        {
            await RequestReadAsync(call.Host, orderId.Trim(), ct);
        }

        return Answer(AcceptedStatus, "Accepted.");
    }

    /// <summary>Asks the host to read the order, when the host can.</summary>
    /// <param name="host">The host API of the call.</param>
    /// <param name="orderId">The gateway order id to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the host has taken the request.</returns>
    private async Task RequestReadAsync(IPluginHostApi host, string orderId, CancellationToken ct)
    {
        if (host is not IPluginHostPaymentApi paymentHost)
        {
            // A host without the capability still reads pending orders on its own schedule, so the notification is accepted.
            _logger.LogWarning("The host cannot be asked to read an order, so the order read was skipped");
            return;
        }

        await paymentHost.RequestOrderReadAsync(orderId, ct);
    }

    /// <summary>Finds the signature header of a notification, whatever the case of its name.</summary>
    /// <param name="call">The callback.</param>
    /// <returns>The first value of the header, or <see langword="null"/> when there is none.</returns>
    private static string? SignatureOf(PluginCall call)
    {
        return call.Headers
            .FirstOrDefault(h => string.Equals(h.Key, SquareWebhookSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            .Value?.FirstOrDefault();
    }

    /// <summary>Builds the plain text answer Square reads the status of.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="sentence">A short sentence for whoever reads the delivery log.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Answer(int status, string sentence)
    {
        return PluginReply.Raw(status, Encoding.UTF8.GetBytes(sentence), TextContentType);
    }
}
