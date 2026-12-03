using System.Text;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>Reading the body of a notification into the order the host should read.</summary>
public sealed class SquareWebhookReaderTests
{
    /// <summary>Reads a body text.</summary>
    /// <param name="body">The body text.</param>
    /// <returns>The order to read, or <see langword="null"/>.</returns>
    private static string? OrderToRead(string body)
    {
        return new SquareWebhookReader().Read(Encoding.UTF8.GetBytes(body))?.OrderToRead;
    }

    /// <summary>The order of an order event and of a payment event is the one to read.</summary>
    [Fact]
    public void Read_OrderAndPaymentEvents_NameTheOrder()
    {
        Assert.Equal(SquareSamples.OrderId, OrderToRead(WebhookCalls.OrderUpdated(SquareSamples.OrderId)));
        Assert.Equal(SquareSamples.OrderId, OrderToRead(WebhookCalls.PaymentUpdated(SquareSamples.OrderId)));
        Assert.Equal(
            SquareSamples.OrderId,
            OrderToRead(WebhookCalls.OrderUpdated(SquareSamples.OrderId).Replace("order_updated", "order_created").Replace("order.updated", "order.created")));
    }

    /// <summary>Other events, events without an order and a type that does not match the member name no order.</summary>
    [Fact]
    public void Read_OtherEventsAndMissingOrders_NameNoOrder()
    {
        Assert.Null(OrderToRead(WebhookCalls.OtherEvent()));
        Assert.Null(OrderToRead("{\"type\":\"order.updated\",\"data\":{\"object\":{\"order_updated\":{}}}}"));
        Assert.Null(OrderToRead("{\"type\":\"order.updated\",\"data\":{\"object\":{\"order_updated\":{\"order_id\":\" \"}}}}"));
        Assert.Null(OrderToRead("{\"type\":\"order.updated\"}"));
        Assert.Null(OrderToRead("{\"data\":{\"object\":{\"order_updated\":{\"order_id\":\"O1\"}}}}"));
        Assert.Null(OrderToRead("{}"));
    }

    /// <summary>A body that is not JSON, or not an object, is not a notification.</summary>
    [Fact]
    public void Read_NotANotification_ReadsAsNothing()
    {
        Assert.Null(new SquareWebhookReader().Read("not json"u8));
        Assert.Null(new SquareWebhookReader().Read("[1]"u8));
        Assert.Null(new SquareWebhookReader().Read("null"u8));
    }

    /// <summary>A dispute event names the disputed payment and no order to read.</summary>
    [Fact]
    public void Read_DisputeEvent_NamesThePaymentToResolve()
    {
        var read = new SquareWebhookReader().Read(Encoding.UTF8.GetBytes(WebhookCalls.DisputeCreated("PAYSYNTH")));

        Assert.Null(read?.OrderToRead);
        Assert.Equal("PAYSYNTH", read?.PaymentToResolve);
        Assert.Null(new SquareWebhookReader().Read(Encoding.UTF8.GetBytes(WebhookCalls.OrderUpdated("O1")))?.PaymentToResolve);
    }
}
