namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>The names of the calls this plugin makes, as they appear in an error message and a log line.</summary>
internal static class SquareOperations
{
    /// <summary>Creating a payment link.</summary>
    public const string CreatePaymentLink = "create payment link";

    /// <summary>Reading an order.</summary>
    public const string GetOrder = "get order";

    /// <summary>Reading a location.</summary>
    public const string GetLocation = "get location";

    /// <summary>Cancelling an order.</summary>
    public const string CancelOrder = "cancel order";

    /// <summary>Reading a payment.</summary>
    public const string GetPayment = "get payment";

    /// <summary>Listing the disputes of a location.</summary>
    public const string ListDisputes = "list disputes";

    /// <summary>Reading a refund.</summary>
    public const string GetRefund = "get refund";

    /// <summary>Creating a refund.</summary>
    public const string CreateRefund = "create refund";
}
