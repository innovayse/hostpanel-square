using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>Starting a payment: the payment link that is sent, the page the payer is handed to and what is refused before any call.</summary>
public sealed class SquareCreatePaymentTests
{
    /// <summary>The return address the sample instruction carries.</summary>
    private const string ReturnUrl = "https://panel.example.test/invoices/INV-1/return";

    /// <summary>Builds the sample instruction.</summary>
    /// <param name="description">The description, or <see langword="null"/> for none.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>The instruction.</returns>
    private static PaymentInstruction Instruction(string? description = "Hosting, one month", long amountMinor = 1050)
    {
        return new PaymentInstruction("INV-1", amountMinor, ReturnUrl, description, "en");
    }

    /// <summary>Reads the JSON body of the only request the harness received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The parsed body; the caller disposes it.</returns>
    private static JsonDocument SentBody(GatewayHarness harness)
    {
        return JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
    }

    /// <summary>A sandbox payment posts one payment link to the sandbox host and hands the payer the checkout page and the order id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_CreatesAPaymentLinkInTheSandbox()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.OrderId, session.GatewayOrderId);
        Assert.Equal(SquareSamples.CheckoutUrl, session.RedirectUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("connect.squareupsandbox.com", request.Host);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
        Assert.Equal("2024-10-17", request.Headers["Square-Version"]);
    }

    /// <summary>The body carries the amount in whole minor units, the currency, the location of the mode, the return address and the order number.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheAmountTheLocationAndTheReturnAddress()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        using var body = SentBody(harness);
        var quickPay = body.RootElement.GetProperty("quick_pay");
        Assert.Equal("Hosting, one month", quickPay.GetProperty("name").GetString());
        Assert.Equal(1050, quickPay.GetProperty("price_money").GetProperty("amount").GetInt64());
        Assert.Equal("USD", quickPay.GetProperty("price_money").GetProperty("currency").GetString());
        Assert.Equal(GatewayHarness.SandboxLocation, quickPay.GetProperty("location_id").GetString());
        Assert.Equal(ReturnUrl, body.RootElement.GetProperty("checkout_options").GetProperty("redirect_url").GetString());
        Assert.Equal("INV-1", body.RootElement.GetProperty("payment_note").GetString());
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("idempotency_key").GetString()));
    }

    /// <summary>A currency without decimals is sent as it is, since Square counts whole units for it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsWholeUnitsForACurrencyWithoutDecimals()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [SquareConfigKeys.Currency] = "JPY" });
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 1050), CancellationToken.None);

        using var body = SentBody(harness);
        var money = body.RootElement.GetProperty("quick_pay").GetProperty("price_money");
        Assert.Equal(1050, money.GetProperty("amount").GetInt64());
        Assert.Equal("JPY", money.GetProperty("currency").GetString());
    }

    /// <summary>The largest amount a long holds is sent exactly, with no rounding and no overflow.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheLargestAmountExactly()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: long.MaxValue), CancellationToken.None);

        using var body = SentBody(harness);
        Assert.Equal(long.MaxValue, body.RootElement.GetProperty("quick_pay").GetProperty("price_money").GetProperty("amount").GetInt64());
    }

    /// <summary>A production payment goes to the production host with the production token and location.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UsesTheProductionHostTokenAndLocationInProductionMode()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [SquareConfigKeys.Mode] = "production" });
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink(url: "https://square.link/u/SyntheticLink"));

        var session = await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal("https://square.link/u/SyntheticLink", session.RedirectUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("connect.squareup.com", request.Host);
        Assert.Equal("Bearer " + GatewayHarness.ProductionToken, request.Headers["Authorization"]);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(GatewayHarness.ProductionLocation, body.RootElement.GetProperty("quick_pay").GetProperty("location_id").GetString());
    }

    /// <summary>Without a description the order number is the name of the item.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NamesTheItemAfterTheOrderNumberWithoutADescription()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction(description: null), CancellationToken.None);

        using var body = SentBody(harness);
        Assert.Equal("INV-1", body.RootElement.GetProperty("quick_pay").GetProperty("name").GetString());
    }

    /// <summary>A description longer than Square takes is cut to the limit.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_CutsADescriptionThatIsTooLong()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction(description: new string('x', 400)), CancellationToken.None);

        using var body = SentBody(harness);
        Assert.Equal(255, body.RootElement.GetProperty("quick_pay").GetProperty("name").GetString()!.Length);
    }

    /// <summary>The same request repeated gets the same idempotency key, and a changed amount gets another.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RepeatsTheKeyOnlyForTheSameRequest()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 2000), CancellationToken.None);

        var keys = harness.Handler.Requests.Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("idempotency_key").GetString()).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>A return address that is not an absolute https address is refused before any call.</summary>
    /// <param name="returnUrl">The return address.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://panel.example.test/return")]
    [InlineData("/relative/return")]
    [InlineData("")]
    public async Task CreatePaymentAsync_RefusesAReturnAddressThatIsNotHttps(string returnUrl)
    {
        var harness = new GatewayHarness();
        var instruction = new PaymentInstruction("INV-1", 1050, returnUrl, "Hosting", "en");

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A zero or negative amount, or a blank order number, is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnAmountOrAnOrderNumberThatIsNotUsable()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: 0), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.CreatePaymentAsync(Instruction(amountMinor: -5), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(new PaymentInstruction(" ", 1050, ReturnUrl, null, null), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.CreatePaymentAsync(null!, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A checkout page that is not Square's own, not https, or missing is never handed to the host, and neither is an answer without an order.</summary>
    /// <param name="orderId">The order id of the answer, or <see langword="null"/> for none.</param>
    /// <param name="url">The checkout address of the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(SquareSamples.OrderId, "https://evil.example.test/u/abc")]
    [InlineData(SquareSamples.OrderId, "http://sandbox.square.link/u/abc")]
    [InlineData(SquareSamples.OrderId, "https://connect.squareup.com/v2/checkout?c=1")]
    [InlineData(SquareSamples.OrderId, null)]
    [InlineData(null, SquareSamples.CheckoutUrl)]
    [InlineData("", SquareSamples.CheckoutUrl)]
    public async Task CreatePaymentAsync_RefusesAnAnswerThatIsNotSquaresOwn(string? orderId, string? url)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink(orderId, url));

        await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));
    }

    /// <summary>A refusal by Square is raised with its status and code, and neither the token nor the free-text detail appears in it or in the log.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RaisesARefusalWithoutTheTokenOrTheDetail()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.BadRequest, SquareSamples.Error("INVALID_VALUE"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.CreatePaymentAsync(Instruction(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadRequest, ex.Status);
        Assert.Equal("INVALID_VALUE", ex.Code);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
        Assert.All(harness.Logger.Entries, entry => Assert.DoesNotContain(GatewayHarness.SandboxToken, entry.Message, StringComparison.Ordinal));
        Assert.All(harness.Logger.Entries, entry => Assert.DoesNotContain(SquareSamples.Detail, entry.Message, StringComparison.Ordinal));
    }
}
