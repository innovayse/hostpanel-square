using System.Text;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Domain;

/// <summary>The signature check of a webhook notification.</summary>
public sealed class SquareWebhookSignatureTests
{
    /// <summary>The body every test signs.</summary>
    private const string Body = "{\"type\":\"order.updated\"}";

    /// <summary>Runs the check on a body text.</summary>
    /// <param name="signature">The signature header value.</param>
    /// <param name="url">The notification URL.</param>
    /// <param name="key">The signature key.</param>
    /// <returns>The result of the check.</returns>
    private static bool Check(string? signature, string url = WebhookCalls.NotificationUrl, string key = WebhookCalls.SignatureKey)
    {
        return SquareWebhookSignature.Matches(url, Encoding.UTF8.GetBytes(Body), signature, key);
    }

    /// <summary>The header name is the one Square documents.</summary>
    [Fact]
    public void HeaderName_IsTheOneSquareDocuments()
    {
        Assert.Equal("x-square-hmacsha256-signature", SquareWebhookSignature.HeaderName);
    }

    /// <summary>The base64 HMAC-SHA256 of the URL and the body, made with the key, matches.</summary>
    [Fact]
    public void Matches_SignatureOfUrlAndBody_IsTrue()
    {
        Assert.True(Check(WebhookCalls.Sign(Body)));
    }

    /// <summary>Spaces around the header value do not change the answer.</summary>
    [Fact]
    public void Matches_SignatureWithSurroundingSpaces_IsTrue()
    {
        Assert.True(Check("  " + WebhookCalls.Sign(Body) + " "));
    }

    /// <summary>A missing, blank, wrong-key, wrong-URL and truncated signature all fail.</summary>
    [Fact]
    public void Matches_AnythingElse_IsFalse()
    {
        var good = WebhookCalls.Sign(Body);

        Assert.False(Check(null));
        Assert.False(Check(string.Empty));
        Assert.False(Check("  "));
        Assert.False(Check(WebhookCalls.Sign(Body, key: "other")));
        Assert.False(Check(WebhookCalls.Sign(Body, url: "https://other.example.test/x")));
        Assert.False(Check(good[..^2]));
        Assert.False(Check(good + "A"));
        Assert.False(Check(good, url: "https://other.example.test/x"));
    }
}
