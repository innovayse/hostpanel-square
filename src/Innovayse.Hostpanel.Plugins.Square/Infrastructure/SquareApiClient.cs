using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Square API calls this plugin uses: payment links, orders, payments and refunds. It
/// talks to the one host of its mode, turns every failure into a <see cref="SquareApiException"/> and never logs or
/// reports the access token or a response body.
/// </summary>
internal sealed class SquareApiClient : ISquareApi
{
    /// <summary>The scheme the access token is sent under.</summary>
    private const string BearerScheme = "Bearer";

    /// <summary>The header that pins the API version.</summary>
    private const string VersionHeader = "Square-Version";

    /// <summary>The media type of every request and answer.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The member of the create-payment-link answer that holds the link.</summary>
    private const string PaymentLinkMember = "payment_link";

    /// <summary>The member of the retrieve-location answer that holds the location.</summary>
    private const string LocationMember = "location";

    /// <summary>The member of the retrieve-order answer that holds the order.</summary>
    private const string OrderMember = "order";

    /// <summary>The member of the get-payment answer that holds the payment.</summary>
    private const string PaymentMember = "payment";

    /// <summary>The member of the refund answers that holds the refund.</summary>
    private const string RefundMember = "refund";

    /// <summary>The most bytes of an answer that are read; every answer this plugin expects is far smaller.</summary>
    private const int MaxResponseBytes = 1024 * 1024;

    /// <summary>The longest one call to Square may take, headers and body together.</summary>
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>HTTP client used for every call to Square.</summary>
    private readonly HttpClient _http;

    /// <summary>The host of the mode this client talks to; the two environments never share one.</summary>
    private readonly string _baseAddress;

    /// <summary>
    /// The access token every call is authorised with; never written to a log or an exception message.
    /// </summary>
    private readonly string _accessToken;

    /// <summary>Structured logger; the token and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Sends every request with a deadline, checks the host and reads the answer with a size limit.</summary>
    private readonly PluginHttp _plugin;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The mode, which decides the host.</param>
    /// <param name="accessToken">The Square access token of the mode.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the timeout of every call runs on.</param>
    public SquareApiClient(
        HttpClient http, SquareMode mode, string accessToken, ILogger logger, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        _http = http;
        _baseAddress = SquareEndpoints.BaseAddress(mode);
        _accessToken = accessToken;
        _logger = logger;
        _plugin = new PluginHttp(time);
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquarePaymentLink> CreatePaymentLinkAsync(
        PaymentInstruction instruction,
        SquareCurrency currency,
        string locationId,
        IReadOnlyList<SquareOrderLine> lines,
        string? buyerEmail,
        string? merchantSupportEmail,
        SquareAcceptedMethods methods,
        string idempotencyKey,
        CancellationToken ct)
    {
        var body = SquareRequests.CreatePaymentLink(
            instruction, currency, locationId, lines, buyerEmail, merchantSupportEmail, methods, idempotencyKey);
        var text = await SendAsync(
            HttpMethod.Post, SquareEndpoints.PaymentLinks, SquareOperations.CreatePaymentLink, body, ct);
        return Read<SquarePaymentLinkWire>(text, PaymentLinkMember, SquareOperations.CreatePaymentLink).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquareLocation> GetLocationAsync(string locationId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, SquareEndpoints.Location(locationId), SquareOperations.GetLocation, null, ct);
        return Read<SquareLocationWire>(text, LocationMember, SquareOperations.GetLocation).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquareOrder> CancelOrderAsync(
        string orderId, long version, string locationId, string idempotencyKey, CancellationToken ct)
    {
        var body = SquareRequests.CancelOrder(locationId, version, idempotencyKey);
        var text = await SendAsync(
            HttpMethod.Put, SquareEndpoints.Order(orderId), SquareOperations.CancelOrder, body, ct);
        return Read<SquareOrderWire>(text, OrderMember, SquareOperations.CancelOrder).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquareOrder> GetOrderAsync(string orderId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, SquareEndpoints.Order(orderId), SquareOperations.GetOrder, null, ct);
        return Read<SquareOrderWire>(text, OrderMember, SquareOperations.GetOrder).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquarePayment> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, SquareEndpoints.Payment(paymentId), SquareOperations.GetPayment, null, ct);
        return Read<SquarePaymentWire>(text, PaymentMember, SquareOperations.GetPayment).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquareDisputePage> ListDisputesAsync(string locationId, string? cursor, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, SquareEndpoints.DisputesOf(locationId, cursor), SquareOperations.ListDisputes, null, ct);
        try
        {
            return JsonSerializer.Deserialize<SquareDisputePageWire>(text)?.ToDomain()
                ?? throw Fail(SquareOperations.ListDisputes, SquareFailureKind.Unreadable);
        }
        catch (JsonException)
        {
            throw Fail(SquareOperations.ListDisputes, SquareFailureKind.Unreadable);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquareRefund> GetRefundAsync(string refundId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, SquareEndpoints.Refund(refundId), SquareOperations.GetRefund, null, ct);
        return Read<SquareRefundWire>(text, RefundMember, SquareOperations.GetRefund).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="SquareApiException">Square refused the call or could not be reached.</exception>
    public async Task<SquareRefund> CreateRefundAsync(
        string paymentId,
        SquareCurrency currency,
        long amountMinor,
        string hostRefundId,
        string idempotencyKey,
        CancellationToken ct)
    {
        var body = SquareRequests.Refund(paymentId, currency, amountMinor, hostRefundId, idempotencyKey);
        var text = await SendAsync(
            HttpMethod.Post, SquareEndpoints.Refunds, SquareOperations.CreateRefund, body, ct);
        return Read<SquareRefundWire>(text, RefundMember, SquareOperations.CreateRefund).ToDomain();
    }

    /// <summary>Reads a success body into a wire record.</summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="member">The member of the answer that holds the record.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The record.</returns>
    /// <exception cref="SquareApiException">The body is not the JSON the call promises.</exception>
    private T Read<T>(string text, string member, string operation)
        where T : class
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(member, out var element)
                && element.Deserialize<T>() is { } value)
            {
                return value;
            }
        }
        catch (JsonException)
        {
            // The text is not JSON: reported as unreadable, without the parser's detail.
            throw Fail(operation, SquareFailureKind.Unreadable);
        }

        // Valid JSON that is not the record the call promises.
        throw Fail(operation, SquareFailureKind.Unreadable);
    }

    /// <summary>Sends an authorised call and returns the body of a success answer.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the API host.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation the caller asked for stays one.</param>
    /// <returns>The response body text.</returns>
    /// <exception cref="SquareApiException">
    /// Square answered with a failure status, from a host that was not called, or with more than the bounded size, or
    /// could not be reached in time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method, string path, string operation, string? jsonBody, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(_baseAddress + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _accessToken);
        request.Headers.TryAddWithoutValidation(VersionHeader, SquareEndpoints.ApiVersion);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        try
        {
            // The headers only, so the bound applies while the body is read and not after the stack buffered it. The
            // response is disposed when this block is left, which releases the connection.
            using var response = await _plugin.SendAsync(_http, request, RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, request.RequestUri!);
            var bytes = await _plugin.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            var text = Encoding.UTF8.GetString(bytes);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, response.StatusCode, text);
        }
        catch (PluginHttpException ex)
        {
            // The one place a fault of the shared HTTP steps becomes this plugin's failure kind.
            throw Fail(operation, KindOf(ex.Fault));
        }
    }

    /// <summary>Logs a failure that was not a refusal and builds its exception.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <returns>The exception, for the caller to throw.</returns>
    private SquareApiException Fail(string operation, SquareFailureKind kind)
    {
        _logger.LogWarning("Square {Operation} failed: {Kind}", operation, kind);
        return new SquareApiException(operation, kind);
    }

    /// <summary>Builds the exception for a failure answer, taking only the first error code from the body.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The response body text; read for the code and discarded.</param>
    /// <returns>The exception.</returns>
    private SquareApiException Failure(string operation, HttpStatusCode status, string text)
    {
        string? code = null;
        try
        {
            var errors = JsonSerializer.Deserialize<SquareErrorListWire>(text)?.Errors;
            code = SquareErrorCodes.Normalize(errors?.FirstOrDefault()?.Code);
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning("Square {Operation} answered HTTP {Status} {Code}", operation, (int)status, code);
        return new SquareApiException(operation, KindOf(status), status, code);
    }

    /// <summary>Tells the kind of failure an HTTP status is: too many calls, a fault of Square, or a refusal.</summary>
    /// <param name="status">The HTTP status of a failure answer.</param>
    /// <returns>The kind.</returns>
    private static SquareFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.TooManyRequests => SquareFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => SquareFailureKind.ServerError,
            _ => SquareFailureKind.Refused,
        };
    }

    /// <summary>Tells the kind of failure a fault of the shared HTTP steps is.</summary>
    /// <param name="fault">What went wrong in the call.</param>
    /// <returns>The kind.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="fault"/> is not a fault this plugin knows.
    /// </exception>
    private static SquareFailureKind KindOf(PluginHttpFault fault)
    {
        return fault switch
        {
            PluginHttpFault.TooLarge => SquareFailureKind.TooLarge,
            PluginHttpFault.UnexpectedHost => SquareFailureKind.ForeignAddress,
            PluginHttpFault.Transport => SquareFailureKind.Transport,
            PluginHttpFault.TimedOut => SquareFailureKind.Timeout,
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, "Unknown HTTP fault."),
        };
    }
}
