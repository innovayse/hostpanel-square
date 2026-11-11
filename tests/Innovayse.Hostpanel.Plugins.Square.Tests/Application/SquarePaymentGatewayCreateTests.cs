using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// Starting a payment: the payment link that is sent, the page the payer is handed to and what is refused.
/// </summary>
public sealed class SquarePaymentGatewayCreateTests
{
    /// <summary>Builds a harness whose fake Square answers the create call with the sample link.</summary>
    /// <param name="harness">The harness to set up; a default sandbox harness when <see langword="null"/>.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness LinkHarness(GatewayHarness? harness = null)
    {
        harness ??= new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());
        return harness;
    }

    /// <summary>
    /// A sandbox payment posts one payment link to the sandbox host and hands the payer the page and the order.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SandboxMode_PostsOneLinkToTheSandboxHost()
    {
        var harness = LinkHarness();

        var session = await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.OrderId, session.GatewayOrderId);
        Assert.Equal(SquareSamples.CheckoutUrl, session.RedirectUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("connect.squareupsandbox.com", request.Host);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
        Assert.Equal("2024-10-17", request.Headers["Square-Version"]);
    }

    /// <summary>
    /// The body carries the amount in whole minor units, the currency, the location, the return address and the note.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsAmountLocationReturnAddressAndNote()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("Hosting, one month", body.QuickPay.Name);
        Assert.Equal(new SquareMoneyWire(1050, "USD"), body.QuickPay.PriceMoney);
        Assert.Equal(GatewayHarness.SandboxLocation, body.QuickPay.LocationId);
        Assert.Equal(SquareSamples.ReturnUrl, body.CheckoutOptions.RedirectUrl);
        Assert.Equal("INV-1", body.PaymentNote);
        Assert.False(string.IsNullOrEmpty(body.IdempotencyKey));
    }

    /// <summary>A currency without decimals is sent as it is, since Square counts whole units for it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_CurrencyWithoutDecimals_SendsWholeUnits()
    {
        var harness = LinkHarness(GatewayHarness.With(SquareConfigKeys.Currency, "JPY"));

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(amountMinor: 1050), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal(new SquareMoneyWire(1050, "JPY"), body.QuickPay.PriceMoney);
    }

    /// <summary>The largest amount a long holds is sent exactly, with no rounding and no overflow.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LargestAmount_IsSentExactly()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(
            SquareSamples.Instruction(amountMinor: long.MaxValue), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal(long.MaxValue, body.QuickPay.PriceMoney.Amount);
    }

    /// <summary>A production payment goes to the production host with the production token and location.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ProductionMode_UsesTheProductionHostTokenAndLocation()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.Mode, "production");
        harness.Handler.Reply(
            HttpMethod.Post,
            SquareSamples.PaymentLinksPath,
            HttpStatusCode.OK,
            SquareSamples.PaymentLink(url: "https://square.link/u/SyntheticLink"));

        var session = await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        Assert.Equal("https://square.link/u/SyntheticLink", session.RedirectUrl);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("connect.squareup.com", request.Host);
        Assert.Equal("Bearer " + GatewayHarness.ProductionToken, request.Headers["Authorization"]);
        Assert.Equal(
            GatewayHarness.ProductionLocation, request.Read<SquarePaymentLinkRequestWire>().QuickPay.LocationId);
    }

    /// <summary>Without a description the order number is the name of the item.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoDescription_NamesTheItemAfterTheOrderNumber()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(description: null), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("INV-1", body.QuickPay.Name);
    }

    /// <summary>A description longer than Square takes is cut to the limit.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_DescriptionOver255Characters_IsCutToTheLimit()
    {
        var harness = LinkHarness();
        var instruction = SquareSamples.Instruction(description: new string('x', 400));

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal(255, body.QuickPay.Name.Length);
    }

    /// <summary>The same request repeated gets the same idempotency key, and a changed amount gets another.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SameRequestRepeated_RepeatsTheKeyOnlyForTheSameRequest()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(amountMinor: 2000), CancellationToken.None);

        var keys = harness.Handler.Requests.Select(r => r.Read<SquarePaymentLinkRequestWire>().IdempotencyKey).ToList();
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
    public async Task CreatePaymentAsync_ReturnAddressNotHttps_ThrowsBeforeAnyCall(string returnUrl)
    {
        var harness = new GatewayHarness();
        var instruction = new PaymentInstruction("INV-1", 1050, returnUrl, "Hosting", "en");

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A zero or negative amount, a blank order number or no instruction is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AmountOrOrderNumberNotUsable_ThrowsBeforeAnyCall()
    {
        var harness = new GatewayHarness();
        var blankOrder = new PaymentInstruction(" ", 1050, SquareSamples.ReturnUrl, null, null);

        var zero = SquareSamples.Instruction(amountMinor: 0);
        var negative = SquareSamples.Instruction(amountMinor: -5);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(zero, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(negative, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(blankOrder, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => harness.Gateway.CreatePaymentAsync(null!, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout page that is not Square's own, is of the other mode, is not https or is missing is never handed to
    /// the host: the failure says the address is not Square's, and neither the message nor the log repeats it.
    /// </summary>
    /// <param name="url">The checkout address of the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://evil.example.test/u/abc")]
    [InlineData("http://sandbox.square.link/u/abc")]
    [InlineData("https://square.link/u/abc")]
    [InlineData("https://connect.squareup.com/v2/checkout?c=1")]
    [InlineData(null)]
    public async Task CreatePaymentAsync_AddressNotSquaresOwnForTheMode_ThrowsAForeignAddress(string? url)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            SquareSamples.PaymentLinksPath,
            HttpStatusCode.OK,
            SquareSamples.PaymentLink(SquareSamples.OrderId, url));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));

        Assert.Equal(SquareFailureKind.ForeignAddress, ex.Kind);
        Assert.Equal("Square create payment link failed: the checkout address is not Square's own.", ex.Message);
        Assert.All(
            harness.Logger.Entries.Select(e => e.Message).Append(ex.ToString()),
            text => Assert.DoesNotContain(url ?? "<none>", text, StringComparison.Ordinal));
    }

    /// <summary>An answer without an order id is never handed to the host, and the failure says so.</summary>
    /// <param name="orderId">The order id of the answer, <see langword="null"/> or empty.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task CreatePaymentAsync_AnswerWithoutAnOrderId_ThrowsAMissingOrderId(string? orderId)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            SquareSamples.PaymentLinksPath,
            HttpStatusCode.OK,
            SquareSamples.PaymentLink(orderId, SquareSamples.CheckoutUrl));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));

        Assert.Equal(SquareFailureKind.MissingOrderId, ex.Kind);
        Assert.Equal("Square create payment link failed: the answer names no order.", ex.Message);
        Assert.All(
            harness.Logger.Entries,
            e => Assert.DoesNotContain(SquareSamples.CheckoutUrl, e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A refusal by Square is raised with its status and code, and neither the token nor the detail is in it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_Refusal_RaisesWithoutTheTokenOrTheDetail()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            SquareSamples.PaymentLinksPath,
            HttpStatusCode.BadRequest,
            SquareSamples.Error("INVALID_VALUE"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadRequest, ex.Status);
        Assert.Equal("INVALID_VALUE", ex.Code);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Entries,
            e => Assert.DoesNotContain(GatewayHarness.SandboxToken, e.Message, StringComparison.Ordinal));
        Assert.All(
            harness.Logger.Entries,
            e => Assert.DoesNotContain(SquareSamples.Detail, e.Message, StringComparison.Ordinal));
    }
}
