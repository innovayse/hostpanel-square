using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;

/// <summary>The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.</summary>
internal static class SquareConfigKeys
{
    /// <summary>The mode, <c>sandbox</c> or <c>production</c>.</summary>
    public const string Mode = "mode";

    /// <summary>The alphabetic ISO 4217 currency the plugin charges in.</summary>
    public const string Currency = "currency";

    /// <summary>The Square sandbox access token, used in sandbox mode; stored encrypted by the host.</summary>
    public const string SandboxAccessToken = "sandbox_access_token";

    /// <summary>The Square production access token, used in production mode; stored encrypted by the host.</summary>
    public const string ProductionAccessToken = "production_access_token";

    /// <summary>The id of the sandbox location payments are taken at.</summary>
    public const string SandboxLocationId = "sandbox_location_id";

    /// <summary>The id of the production location payments are taken at.</summary>
    public const string ProductionLocationId = "production_location_id";

    /// <summary>The address the checkout page shows for questions about a payment; optional.</summary>
    public const string MerchantSupportEmail = "merchant_support_email";

    /// <summary>Whether Apple Pay is offered on the checkout page; optional, unset keeps Square's choice.</summary>
    public const string AcceptApplePay = "accept_apple_pay";

    /// <summary>Whether Google Pay is offered on the checkout page; optional, unset keeps Square's choice.</summary>
    public const string AcceptGooglePay = "accept_google_pay";

    /// <summary>Whether Cash App Pay is offered on the checkout page; optional, unset keeps Square's choice.</summary>
    public const string AcceptCashAppPay = "accept_cash_app_pay";

    /// <summary>Whether Afterpay or Clearpay is offered on the checkout page; optional, unset keeps Square's choice.</summary>
    public const string AcceptAfterpayClearpay = "accept_afterpay_clearpay";

    /// <summary>The signature key of the sandbox webhook subscription; stored encrypted by the host.</summary>
    public const string SandboxWebhookSignatureKey = "sandbox_webhook_signature_key";

    /// <summary>The signature key of the production webhook subscription; stored encrypted by the host.</summary>
    public const string ProductionWebhookSignatureKey = "production_webhook_signature_key";

    /// <summary>The notification URL of the sandbox webhook subscription, exactly as Square has it.</summary>
    public const string SandboxWebhookNotificationUrl = "sandbox_webhook_notification_url";

    /// <summary>The notification URL of the production webhook subscription, exactly as Square has it.</summary>
    public const string ProductionWebhookNotificationUrl = "production_webhook_notification_url";

    /// <summary>Gets the setting key that holds the access token of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string AccessToken(SquareMode mode)
    {
        return SquareModes.Select(mode, SandboxAccessToken, ProductionAccessToken);
    }

    /// <summary>Gets the setting key that holds the location id of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string LocationId(SquareMode mode)
    {
        return SquareModes.Select(mode, SandboxLocationId, ProductionLocationId);
    }

    /// <summary>Gets the setting key that holds the webhook signature key of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string WebhookSignatureKey(SquareMode mode)
    {
        return SquareModes.Select(mode, SandboxWebhookSignatureKey, ProductionWebhookSignatureKey);
    }

    /// <summary>Gets the setting key that holds the webhook notification URL of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The setting key.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string WebhookNotificationUrl(SquareMode mode)
    {
        return SquareModes.Select(mode, SandboxWebhookNotificationUrl, ProductionWebhookNotificationUrl);
    }
}
