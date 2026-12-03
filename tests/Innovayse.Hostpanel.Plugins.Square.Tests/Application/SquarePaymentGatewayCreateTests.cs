using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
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
        Assert.Equal("2026-11-18", request.Headers["Square-Version"]);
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
        Assert.Equal("Hosting, one month", body.Order.LineItems[0].Name);
        Assert.Equal(new SquareMoneyWire(1050, "USD"), body.Order.LineItems[0].BasePriceMoney);
        Assert.Equal(GatewayHarness.SandboxLocation, body.Order.LocationId);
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
        Assert.Equal(new SquareMoneyWire(1050, "JPY"), body.Order.LineItems[0].BasePriceMoney);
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
        Assert.Equal(long.MaxValue, body.Order.LineItems[0].BasePriceMoney.Amount);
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
            GatewayHarness.ProductionLocation, request.Read<SquarePaymentLinkRequestWire>().Order.LocationId);
    }

    /// <summary>Without a description the order number is the name of the item.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoDescription_NamesTheItemAfterTheOrderNumber()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(description: null), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("INV-1", body.Order.LineItems[0].Name);
    }

    /// <summary>A description longer than Square takes is cut to the limit.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_DescriptionOver512Characters_IsCutToTheLimit()
    {
        var harness = LinkHarness();
        var instruction = SquareSamples.Instruction(description: new string('x', 600));

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal(512, body.Order.LineItems[0].Name.Length);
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
        Assert.Equal("Square create payment link failed: the address is not Square's own.", ex.Message);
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

    /// <summary>The payer's e-mail address, when the host knows it, prefills the checkout page, trimmed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WithThePayerEmail_PrefillsThePage()
    {
        var harness = LinkHarness();
        var instruction = SquareSamples.Instruction(payerEmail: " payer@example.org ");

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("payer@example.org", body.PrePopulatedData?.BuyerEmail);
    }

    /// <summary>An address that is missing or cannot be sent as it is prefills nothing.</summary>
    /// <param name="email">The address the host gave.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-at-sign")]
    [InlineData("white space@example.org")]
    public async Task CreatePaymentAsync_WithoutAUsableEmail_PrefillsNothing(string? email)
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(payerEmail: email), CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Null(request.Read<SquarePaymentLinkRequestWire>().PrePopulatedData);
        Assert.DoesNotContain("pre_populated_data", request.Body, StringComparison.Ordinal);
    }

    /// <summary>The support address of the settings is shown on the page, and absent while it is empty.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SupportEmailSetting_IsSentAsTheMerchantSupportEmail()
    {
        var harness = LinkHarness(GatewayHarness.With(SquareConfigKeys.MerchantSupportEmail, " help@example.org "));
        var plain = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);
        await plain.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("help@example.org", sent.CheckoutOptions.MerchantSupportEmail);
        var request = Assert.Single(plain.Handler.Requests);
        Assert.DoesNotContain("merchant_support_email", request.Body, StringComparison.Ordinal);
    }

    /// <summary>A support address setting that is not an address is refused before any call, by name.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_BadSupportEmailSetting_IsRefusedBeforeAnyCall()
    {
        var harness = LinkHarness(GatewayHarness.With(SquareConfigKeys.MerchantSupportEmail, "not an address"));

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));

        Assert.Equal(SquareRefusalKind.EmailSettingInvalid, ex.Kind);
        Assert.Contains(SquareConfigKeys.MerchantSupportEmail, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("not an address", ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A payer address or a support address changes what the link holds, so it changes the idempotency key, and the
    /// same request repeated keeps it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_EmailChanged_GivesAnotherIdempotencyKey()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(
            SquareSamples.Instruction(payerEmail: "payer@example.org"), CancellationToken.None);

        var keys = harness.Handler.Requests.Select(r => r.Read<SquarePaymentLinkRequestWire>().IdempotencyKey).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>The order carries the host's order number as its reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsTheOrderNumberAsTheOrderReference()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("INV-1", body.Order.ReferenceId);
        Assert.Equal("1", Assert.Single(body.Order.LineItems).Quantity);
    }

    /// <summary>An order number longer than Square's reference is cut there, and kept whole in the payment note.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_LongOrderNumber_IsCutToTheReferenceLimitAndKeptInTheNote()
    {
        var harness = LinkHarness();
        var number = new string('O', 60);
        var instruction = new PaymentInstruction(number, 1050, SquareSamples.ReturnUrl, "Hosting", "en");

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        var body = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal(40, body.Order.ReferenceId.Length);
        Assert.Equal(number, body.PaymentNote);
    }

    /// <summary>Invoice lines that add up to the amount are sent as the lines of the order.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InvoiceLinesAddingUp_AreSentAsOrderLines()
    {
        var harness = LinkHarness();
        var instruction = SquareSamples.InstructionWithLines(
            1050, new PaymentInvoiceLine("Hosting", 2, 500), new PaymentInvoiceLine("Domain", 1, 50));

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        var items = Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>().Order.LineItems;
        Assert.Equal(2, items.Count);
        Assert.Equal("Hosting", items[0].Name);
        Assert.Equal("2", items[0].Quantity);
        Assert.Equal(new SquareMoneyWire(500, "USD"), items[0].BasePriceMoney);
        Assert.Equal("Domain", items[1].Name);
    }

    /// <summary>Invoice lines that do not add up to the amount are not sent: one line carries the amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InvoiceLinesNotAddingUp_SendOneLineForTheAmount()
    {
        var harness = LinkHarness();
        var instruction = SquareSamples.InstructionWithLines(1050, new PaymentInvoiceLine("Hosting", 1, 1000));

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        var item = Assert.Single(
            Assert.Single(harness.Handler.Requests).Read<SquarePaymentLinkRequestWire>().Order.LineItems);
        Assert.Equal("Hosting, one month", item.Name);
        Assert.Equal(new SquareMoneyWire(1050, "USD"), item.BasePriceMoney);
    }

    /// <summary>Other lines are another idempotency key, so a changed invoice never meets a reused key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ChangedLines_GetAnotherKey()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(
            SquareSamples.InstructionWithLines(1050, new PaymentInvoiceLine("Hosting", 1, 1050)), CancellationToken.None);
        await harness.Gateway.CreatePaymentAsync(
            SquareSamples.InstructionWithLines(
                1050, new PaymentInvoiceLine("Hosting", 1, 1000), new PaymentInvoiceLine("Domain", 1, 50)),
            CancellationToken.None);

        var keys = harness.Handler.Requests.Select(r => r.Read<SquarePaymentLinkRequestWire>().IdempotencyKey).ToList();
        Assert.NotEqual(keys[0], keys[1]);
    }

    /// <summary>The wallet methods that are set are sent, and those left unset are left out of the body.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WalletSettings_AreSentOnlyWhenSet()
    {
        var harness = LinkHarness(new GatewayHarness(new Dictionary<string, string?>
        {
            [SquareConfigKeys.AcceptApplePay] = "true",
            [SquareConfigKeys.AcceptCashAppPay] = " False ",
        }));

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(
            new SquareAcceptedMethodsWire(true, null, false, null),
            request.Read<SquarePaymentLinkRequestWire>().CheckoutOptions.AcceptedPaymentMethods);
        Assert.Contains("\"apple_pay\":true", request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("google_pay", request.Body, StringComparison.Ordinal);
    }

    /// <summary>With no wallet setting nothing about wallets is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoWalletSettings_SendNoAcceptedMethods()
    {
        var harness = LinkHarness();

        await harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.DoesNotContain("accepted_payment_methods", request.Body, StringComparison.Ordinal);
    }

    /// <summary>A wallet setting that is neither true nor false is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_WalletSettingNotTrueOrFalse_IsRefusedBeforeAnyCall()
    {
        var harness = LinkHarness(GatewayHarness.With(SquareConfigKeys.AcceptGooglePay, "maybe"));

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.CreatePaymentAsync(SquareSamples.Instruction(), CancellationToken.None));

        Assert.Equal(SquareRefusalKind.FlagSettingInvalid, refusal.Kind);
        Assert.Contains(SquareConfigKeys.AcceptGooglePay, refusal.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
