using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>The webhook: who it accepts, what it asks the host to read and what it never does.</summary>
public sealed class SquareWebhookTests
{
    /// <summary>A harness whose sandbox webhook is set up with the test signature key and notification URL.</summary>
    /// <returns>The harness.</returns>
    private static GatewayHarness Harness()
    {
        return new GatewayHarness(new Dictionary<string, string?>
        {
            [SquareConfigKeys.SandboxWebhookSignatureKey] = WebhookCalls.SignatureKey,
            [SquareConfigKeys.SandboxWebhookNotificationUrl] = WebhookCalls.NotificationUrl,
        });
    }

    /// <summary>Reads the text an answer carries.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>A signed order notification asks the host to read the order, and never reaches Square itself.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedOrderUpdated_AsksTheHostToReadTheOrder()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { SquareSamples.OrderId }, host.Requested.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A signed payment notification asks the host to read the order the payment settles.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedPaymentUpdated_AsksTheHostToReadTheOrderOfThePayment()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.PaymentUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { SquareSamples.OrderId }, host.Requested.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The same notification delivered twice is accepted twice and only repeats a harmless request.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_RepeatedDelivery_IsAcceptedEachTimeAndOnlyRepeatsTheRead()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var first = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);
        var second = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(200, first.Status);
        Assert.Equal(200, second.Status);
        Assert.Equal(new[] { SquareSamples.OrderId, SquareSamples.OrderId }, host.Requested.ToArray());
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A signature made with another key is refused with 403 and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_WrongSignature_IsRefusedWith403()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, "another-key"), host), CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A signature made for another notification URL is refused: the URL is part of what is signed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignatureOfAnotherUrl_IsRefusedWith403()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, url: "https://other.example.test/webhook"), host),
            CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A body changed after it was signed is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_BodyChangedAfterSigning_IsRefusedWith403()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var signature = WebhookCalls.Sign(WebhookCalls.OrderUpdated(SquareSamples.OrderId));

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(WebhookCalls.OrderUpdated("OTHERORDER"), signature, host), CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A notification without the signature header is refused with 403 and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_MissingSignature_IsRefusedWith403()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(WebhookCalls.Call(body, null, host), CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A blank or malformed signature is refused with 403.</summary>
    /// <param name="signature">The signature header value.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-base64-at-all")]
    public async Task HandleAsync_BlankOrMalformedSignature_IsRefusedWith403(string signature)
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(WebhookCalls.Call(body, signature, host), CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>With no signature key saved nothing can be verified: 503, and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoSignatureKey_IsAnsweredWith503()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.SandboxWebhookNotificationUrl, WebhookCalls.NotificationUrl);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>With no notification URL saved nothing can be verified: 503, and nothing is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoNotificationUrl_IsAnsweredWith503()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.SandboxWebhookSignatureKey, WebhookCalls.SignatureKey);
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>The key and URL of the other mode are not used: a production key does not open the sandbox webhook.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_KeyOfTheOtherMode_IsNotUsed()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [SquareConfigKeys.ProductionWebhookSignatureKey] = WebhookCalls.SignatureKey,
            [SquareConfigKeys.ProductionWebhookNotificationUrl] = WebhookCalls.NotificationUrl,
        });
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A signed body that is not a notification is answered with 400.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedBodyThatIsNotJson_IsAnsweredWith400()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        const string body = "not json";

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>An event the plugin does not act on is acknowledged and asks for no read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OtherEvent_IsAcceptedWithoutARead()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.OtherEvent();

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A host that cannot be asked to read an order still gets the notification accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutThePaymentApi_IsAcceptedAndNothingIsRead()
    {
        var harness = Harness();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), new PlainHostApi()), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An answer is plain text, and a refusal never repeats the key, the URL or the body.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_Refusal_AnswersPlainTextWithoutSecrets()
    {
        var harness = Harness();
        var body = WebhookCalls.OrderUpdated(SquareSamples.OrderId);

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, "wrong", new RecordingPaymentHostApi()), CancellationToken.None);

        Assert.Equal("text/plain; charset=utf-8", reply.ContentType);
        Assert.DoesNotContain(WebhookCalls.SignatureKey, TextOf(reply));
        Assert.DoesNotContain(WebhookCalls.NotificationUrl, TextOf(reply));
        Assert.DoesNotContain(SquareSamples.OrderId, TextOf(reply));
    }

    /// <summary>A signed dispute notification asks Square which order the payment settles, then asks the host to read it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedDispute_AsksTheHostToReadTheOrderOfTheDisputedPayment()
    {
        var harness = Harness();
        harness.Handler.Reply(
            HttpMethod.Get,
            "/v2/payments/PAYSYNTH",
            System.Net.HttpStatusCode.OK,
            SquareSamples.Payment(id: "PAYSYNTH", orderId: SquareSamples.OrderId));
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.DisputeCreated("PAYSYNTH");

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(200, reply.Status);
        Assert.Equal(new[] { SquareSamples.OrderId }, host.Requested.ToArray());
        Assert.Equal("/v2/payments/PAYSYNTH", Assert.Single(harness.Handler.Requests).Path);
    }

    /// <summary>A dispute with a wrong signature is refused before Square is asked anything.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_DisputeWithWrongSignature_IsRefusedAndNothingIsRead()
    {
        var harness = Harness();
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.DisputeCreated("PAYSYNTH");

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body, "another-key"), host), CancellationToken.None);

        Assert.Equal(403, reply.Status);
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>When Square cannot be asked about the disputed payment the answer is 503, so Square delivers again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_DisputeWhilePaymentCannotBeRead_AnswersUnavailable()
    {
        var harness = Harness();
        harness.Handler.Reply(
            HttpMethod.Get, "/v2/payments/PAYSYNTH", System.Net.HttpStatusCode.ServiceUnavailable, SquareSamples.Error("X"));
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.DisputeCreated("PAYSYNTH");

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
        Assert.DoesNotContain(SquareSamples.Detail, TextOf(reply), StringComparison.Ordinal);
    }

    /// <summary>A dispute while the access token of the mode is missing is answered 503 and names no token.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_DisputeWithoutAnAccessToken_AnswersUnavailable()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?>
        {
            [SquareConfigKeys.SandboxWebhookSignatureKey] = WebhookCalls.SignatureKey,
            [SquareConfigKeys.SandboxWebhookNotificationUrl] = WebhookCalls.NotificationUrl,
            [SquareConfigKeys.SandboxAccessToken] = null,
        });
        var host = new RecordingPaymentHostApi();
        var body = WebhookCalls.DisputeCreated("PAYSYNTH");

        var reply = await harness.Gateway.HandleAsync(
            WebhookCalls.Call(body, WebhookCalls.Sign(body), host), CancellationToken.None);

        Assert.Equal(503, reply.Status);
        Assert.Empty(host.Requested);
    }
}
