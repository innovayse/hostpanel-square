using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The refusals of the plugin: each kind has one sentence, written once, naming only what is safe.</summary>
public sealed class SquareRefusalExceptionTests
{
    /// <summary>Each kind carries itself and its own sentence, with the subject where the kind names one.</summary>
    [Fact]
    public void Message_KindThatNamesASubject_NamesIt()
    {
        var expected = new Dictionary<SquareRefusalKind, (string Subject, string Sentence)>
        {
            [SquareRefusalKind.SettingMissing] =
                ("sandbox_access_token", "Square: 'sandbox_access_token' setting is required."),
            [SquareRefusalKind.ModeSettingInvalid] =
                ("mode", "Square: the 'mode' setting must be 'sandbox' or 'production'."),
            [SquareRefusalKind.AccessTokenInvalid] =
                ("sandbox_access_token", "Square: the 'sandbox_access_token' setting is not a valid access token."),
            [SquareRefusalKind.UnsupportedCurrency] =
                ("XXX", "Square: 'XXX' is not a currency this plugin charges in."),
            [SquareRefusalKind.FlagSettingInvalid] =
                ("accept_apple_pay", "Square: the 'accept_apple_pay' setting must be true or false."),
            [SquareRefusalKind.EmailSettingInvalid] =
                ("merchant_support_email", "Square: the 'merchant_support_email' setting is not an e-mail address."),
        };

        foreach (var (kind, (subject, sentence)) in expected)
        {
            var exception = new SquareRefusalException(kind, subject);

            Assert.Equal(kind, exception.Kind);
            Assert.Equal(sentence, exception.Message);
        }
    }

    /// <summary>The mode mismatch names both modes, and the refund kinds name the payment and the status.</summary>
    [Fact]
    public void Message_KindsThatNameTwoThings_NameBoth()
    {
        Assert.Equal(
            "Square: the order exists in production mode, but the plugin is set to sandbox mode. "
            + "Set the 'mode' setting to match the order.",
            new SquareRefusalException(SquareRefusalKind.ModeMismatch, "production", "sandbox").Message);
        Assert.Equal(
            "Square: the refund of payment P1 was not made, Square reports it as Rejected.",
            new SquareRefusalException(SquareRefusalKind.RefundNotAccepted, "P1", "Rejected").Message);
        Assert.Equal(
            "Square: the refund of payment P1 came back without a refund id, so it cannot be confirmed.",
            new SquareRefusalException(SquareRefusalKind.RefundWithoutId, "P1").Message);
    }

    /// <summary>A kind that names nothing has a fixed sentence.</summary>
    /// <param name="kind">The name of the kind.</param>
    [Theory]
    [InlineData(nameof(SquareRefusalKind.OrderNotPaid))]
    [InlineData(nameof(SquareRefusalKind.RefundedTotalUnreadable))]
    [InlineData(nameof(SquareRefusalKind.RefundNotFound))]
    [InlineData(nameof(SquareRefusalKind.CancelNotAccepted))]
    [InlineData(nameof(SquareRefusalKind.RefundNeedsOnePayment))]
    public void Message_KindThatNamesNothing_IsFixed(string kind)
    {
        var exception = new SquareRefusalException(Enum.Parse<SquareRefusalKind>(kind));

        Assert.StartsWith("Square: ", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("{", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Every defined kind has a sentence, and the refusal reads as a failed operation to the host.</summary>
    [Fact]
    public void Constructor_EveryDefinedKind_HasASentence()
    {
        foreach (var kind in Enum.GetValues<SquareRefusalKind>())
        {
            var exception = new SquareRefusalException(kind, "subject", "detail");

            Assert.IsAssignableFrom<InvalidOperationException>(exception);
            Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        }
    }

    /// <summary>A kind that is not defined is refused, so no refusal can carry a sentence nobody wrote.</summary>
    [Fact]
    public void Constructor_UndefinedKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SquareRefusalException((SquareRefusalKind)0));
    }
}
