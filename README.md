# Hostpanel Square plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are
confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel
documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse.
Clients pay an invoice on Square's own hosted checkout page; the plugin reports the state of the payment to the host,
cancels an unpaid link on request and refunds a paid one on request. It is an external plugin: a separate .NET class library that references only the
published `Hostpanel.Sdk` package.

- Plugin id: `square`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: Square Checkout API, Orders API, Payments API and Refunds API, version `2026-11-18` (raised from `2024-10-17` in 1.5.0, see the changelog) in the `Square-Version`
  header. Production is `https://connect.squareup.com`, the sandbox is `https://connect.squareupsandbox.com`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

### Start a payment

`POST /v2/online-checkout/payment-links` creates one payment link for an `order`.

- The order carries the host's order number as its `reference_id` (cut to the 40 characters Square takes; the whole
  number is also the `payment_note`) and the location of the active mode. Its `line_items` are the invoice lines the
  host sends (`PaymentInstruction.Lines`, SDK 3.11.0) when every line has a name, a positive price and a quantity of at
  most five decimals, and the lines add up exactly to the amount. Otherwise one line carries the whole amount: the
  invoice text, else the order number, cut to 512 characters, quantity 1. The page therefore never shows lines that do
  not match the total. The return address is `checkout_options.redirect_url` and must be an absolute `https` address.
- The optional wallet settings (`accept_apple_pay`, `accept_google_pay`, `accept_cash_app_pay`,
  `accept_afterpay_clearpay`) go as `checkout_options.accepted_payment_methods`. Only a setting that is set is sent; one
  left empty keeps what Square decides for the account.
- The id of the order Square creates for the link is the gateway order id. The payer is sent to the link's `url`.
- Only a Square address of the active mode is ever returned to the host, and the two modes accept different addresses:
  - sandbox: `sandbox.square.link`, and `squareupsandbox.com` with its subdomains;
  - production: `square.link`, and `square.site` and `squareup.com` with their subdomains.
  An address of the other mode, or any other address, fails the payment.
- The `idempotency_key` is a digest of the order number, amount, currency, location, return address, description, order
  lines and wallet settings.
  A retry cannot create a second link, and a changed request never meets Square's refusal of a reused key.
- The payer's e-mail address, when the host knows one and it can be sent as it is, goes as
  `pre_populated_data.buyer_email`, and the `merchant_support_email` setting goes as
  `checkout_options.merchant_support_email`. Both are part of the digest above.

### Read the status

`GET /v2/orders/{id}`, then `GET /v2/payments/{id}` for the one payment of a completed order.

- `Paid` only when the answer is the order that was asked for, is `COMPLETED`, every tender (at most ten, for example a
  gift card and a card) names a payment, and every one of those payments is `COMPLETED`, settles that order, is in the
  same currency the plugin knows and has a positive whole amount. The amount is the sum of the payments'
  `amount_money`, tips excluded. The transaction is the payment id; for an order paid with several payments it is their
  ids joined with `+`, in the order of the tenders.
- A paid order is also looked up among the disputes of the location (`GET /v2/disputes?location_id=...`, read page by
  page, at most 20 pages). A dispute of one of its payments in the state `LOST` or `ACCEPTED` makes the order
  `Reversed` (SDK 3.19.0), with no transaction; open or won disputes leave it `Paid`. A token without the permission to
  read disputes cannot tell: the order stays paid and a warning is logged. Any other failure is raised.
- Anything else that says completed is `Pending` and logs a warning, so it credits nothing.
- Open, draft and unknown orders are `Pending`. A canceled order is `Declined`: a canceled order is never paid.
- An order Square reports with HTTP 404 and the code `NOT_FOUND` stays `Pending`, with a warning in the log, unless the
  access token of the other mode is saved and knows the order: then the plugin raises a clear mode mismatch error. A
  404 is also what a rotated or wrong token answers for an order it cannot see, and the host cannot take a decline back.
- Every other refusal (400, 401, 403, 429), a 404 without that code and an outage are raised, never read as a state, so
  the host asks again.

### Cancel

`GET /v2/orders/{id}`, then `PUT /v2/orders/{id}` with `order.state` `CANCELED`, at the `version` that was read, in the
location of the active mode, under an `idempotency_key` made from the order id and the version. A payment link does not
expire by itself, so cancelling the order is what stops an old link from paying an invoice that was cancelled.

- Only an order that is `OPEN` or `DRAFT` (a payment link order is a draft until the buyer opens the page), has no tender and names its version is cancelled. An order that is `CANCELED` already
  answers already cancelled. A completed order, an unpaid order with a tender, one without a version and one of a state
  the plugin does not know are not cancellable: the money, if any, goes back through a refund.
- An answer that is not the order, or does not show it `CANCELED`, is refused and never reported as cancelled.
- An order Square does not know is not cancellable, after the same look in the other mode as the status read.

### Test Connection

`GET /v2/locations/{id}` with the token and the location of the active mode. A token Square rejects (401 or 403), a
location it does not know (404) and a location that is not `ACTIVE` or is another than the one asked for are
unavailable. A currency setting that differs from the currency of the location is unavailable too, naming both, because
every payment would fail. A location that does not list `CREDIT_CARD_PROCESSING` is degraded. A setting that is missing
or wrong is named. The detail never holds a token or a body.

### Refund

`GET` order, `GET` payment, then `POST /v2/refunds`. Full or partial, in the payment's currency, only for an order
proven paid as above.

- An order paid with several payments is refused (`RefundNeedsOnePayment`) and nothing is sent: a refund names one
  payment, so refund each payment in the Square dashboard.
- When the host passes the payment id the plugin reported as the transaction (`RefundInstruction.TransactionId`, SDK
  3.11.0), only `GET /v2/payments/{id}` is read and the order is not. The payment must be completed and must settle the
  order of the instruction, so a wrong id can never refund another order. Without a payment id the order is read first,
  as before.

- The `idempotency_key` is a digest of the host's refund id, and the refund's `reason` is the host's refund id itself.
- Because Square forgets a key after a while, the payment's `refunded_money` is read first. When it already covers the
  host's earlier refunds plus this amount, the refund happened before and nothing is sent. The plugin then reads the
  payment's `refund_ids` one by one (`GET /v2/refunds/{id}`) and answers the id of the accepted refund whose reason is
  the host's refund id. When none matches, or a refund cannot be read, the call raises and sends nothing.
- A refunded total that is present but not a whole non-negative amount in the payment's currency raises and sends
  nothing.
- A refund that is `REJECTED`, `FAILED` or of an unknown status, or without an id, is raised, never reported as done.
  `PENDING` and `COMPLETED` are accepted.
- The overload without a refund id (`RefundAsync(string, long)`) is not overridden, so the SDK's default throws
  `NotSupportedException`: without the id a refund could not be told from a repeat of itself. The host calls the
  overload that carries the id.
- The `reason` stays the key a retry finds the refund by: the refund request of Square has no other free text member
  that comes back on the refund, as far as its documentation shows.

Amounts: Square takes and reports whole minor units (cents, and whole yen), the same unit the host uses, so nothing is
converted or rounded. An amount in an answer that is not a whole number is a failure.

Answers are read up to 1 MiB, also when they arrive without a length; a larger one is a failure. A call that takes
longer than 30 seconds, headers and body together, is a failure too. Every failure names its kind in the message and in
the log (refused, timeout, transport, unreadable, too large, a checkout address that is not Square's, an answer without
an order). An error code is taken from an answer only when it has the shape of a code (capitals, digits, underscores,
at most 64 characters), so free text never enters a message or a log.

## Settings

Configured on the Integrations page after installing the plugin. The sandbox and production settings are separate: a
mode uses only its own token and location.

- `mode` (select `sandbox` or `production`, required): which environment is used. An empty value means the sandbox;
  any other value is refused before any call, so a typo cannot reach live money.
- `sandbox_access_token` (secret) and `sandbox_location_id` (text): needed in sandbox mode.
- `production_access_token` (secret) and `production_location_id` (text): needed in production mode.
- `sandbox_webhook_signature_key` (secret) and `sandbox_webhook_notification_url` (text), and the `production_` pair:
  optional; the webhook of the mode, see "Webhook" below.
- `merchant_support_email` (text, optional): the address the checkout page shows for questions about a payment. A
  value that is not an address is refused before any call, and the Test Connection check reports it.
- `accept_apple_pay`, `accept_google_pay`, `accept_cash_app_pay`, `accept_afterpay_clearpay` (true or false,
  optional): which wallet methods the checkout page offers, see "Start a payment". Empty keeps Square's choice; any
  other text is refused before any call.
- `currency` (select AUD, CAD, EUR, GBP, JPY, USD, required): the one currency the plugin charges in; it must be the
  currency of the Square account. The host offers Square only for invoices in this currency.

A token is trimmed before it is used, and one that holds anything a bearer header cannot carry (a space, a line break,
a non-ASCII letter) is refused before any call, without being repeated in the message. Tokens are stored encrypted by
the host and never logged. The token of the inactive mode may stay empty, but when it is saved the plugin uses it for
one extra look, to tell an order made in the other mode from one that does not exist.

Refusals the plugin makes itself (a setting that is missing or wrong, a mode mismatch, an order that is not proven
paid, a refund that is not accepted) are `SquareRefusalException`, which carries a `SquareRefusalKind`; a call that
fails is `SquareApiException`, which carries a `SquareFailureKind`. Both live in `Domain/Exceptions`.

## Webhook

The plugin declares the `endpoints` capability and one callback route, `POST /webhook`, and no external origin. In the
Square Developer Dashboard create a webhook subscription (Webhooks, Subscriptions) for the events `order.created`,
`order.updated`, `payment.created`, `payment.updated`, `dispute.created` and `dispute.state.updated`, with the callback address of this route as its notification
URL, and save two settings of the mode that is active:

- `sandbox_webhook_notification_url` / `production_webhook_notification_url` (text): the notification URL of the
  subscription, character for character as it is registered at Square. Square signs this URL together with the body, so
  a URL that differs in any character (a trailing slash, the scheme, the host name) makes every delivery fail the check.
- `sandbox_webhook_signature_key` / `production_webhook_signature_key` (secret): the signature key of the subscription.
  Stored encrypted by the host and never logged.

A notification is accepted only when its `x-square-hmacsha256-signature` header is the base64 HMAC-SHA256 of the
notification URL followed by the raw body, keyed with the signature key, compared in constant time (see
https://developer.squareup.com/docs/webhooks/step3validate). A wrong or missing signature is answered with 403 before
the body is read, an unreadable body with 400, and a missing key or URL with 503, so Square delivers again once they are
saved. Only the key and URL of the active mode are used.

The webhook never settles a payment. An `order.created`, `order.updated`, `payment.created` or `payment.updated` event
makes the plugin ask the host to read that order now (`RequestOrderReadAsync`, with the order id of
`data.object.order_updated.order_id`, `data.object.order_created.order_id` or `data.object.payment.order_id`), and the
host then calls `GetStatusAsync`, which reads Square's own state. A `dispute.created` or `dispute.state.updated` event
names the disputed payment (`data.object.dispute.disputed_payment.payment_id`) and no order, so the plugin reads that
payment (`GET /v2/payments/{id}`) for its `order_id` and asks the host to read that order, which then reports
`Reversed` once the dispute is lost. When the payment cannot be read the answer is 503, so Square delivers again. Every
other event, `refund.updated` included (a refund the host made is already known to it), is acknowledged and ignored. A
repeated delivery (Square retries until it gets a 2xx) only repeats a harmless request. A host that cannot be asked to
read an order still accepts the notification and reads the order on its own schedule. Without the two settings the
plugin works as before, settling by the host's polling.

## Assumptions to verify in the sandbox

These follow Square's published API and have not been run against Square from this repository, because the tests never
reach the network:

- The create-payment-link answer carries `payment_link.order_id` and `payment_link.url`, and the checkout page of the
  `url` is on the hosts listed above for the mode; an address elsewhere is refused and the payment fails.
- An order created by a payment link moves to `COMPLETED` once it is paid, and its `tenders` hold one entry with the
  `payment_id` of the payment for each tender.
- A payment answer has no `refunded_money` while nothing is refunded, and `refunded_money` and `refund_ids` count a
  refund that is still `PENDING`. If not, a retry after Square forgot the idempotency key could send the refund again.
- A refund keeps the `reason` it was created with, and `GET /v2/refunds/{id}` returns it.
- `Square-Version: 2026-11-18` is accepted for all calls, and answers keep the members this plugin reads.
- The create-payment-link request accepts an `order` with `location_id`, `reference_id` (at most 40 characters) and
  `line_items`, and `checkout_options.accepted_payment_methods` with `apple_pay`, `google_pay`, `cash_app_pay` and
  `afterpay_clearpay`; a quantity is decimal text of at most five decimals.
- `GET /v2/disputes` takes `location_id` and `cursor`, lists disputes with `state` and `disputed_payment.payment_id`,
  and a lost dispute is `LOST`, an accepted one `ACCEPTED`. The permission `DISPUTES_READ` is needed.
- The dispute webhooks `dispute.created` and `dispute.state.updated` carry `data.object.dispute.disputed_payment`.
- An order paid with several tenders has one `payment_id` per tender that has a payment.
- `PUT /v2/orders/{id}` accepts `order.state` `CANCELED` with the `location_id` and the `version` of an open order that
  has no tender, answers the order with the state `CANCELED`, and a cancelled order can no longer be paid on its link.
- `GET /v2/locations/{id}` answers `status` `ACTIVE`, the alphabetic `currency` and `capabilities` with
  `CREDIT_CARD_PROCESSING` for a location that takes cards.
- The create-payment-link request accepts `pre_populated_data.buyer_email` and `checkout_options.merchant_support_email`.
- A 404 `NOT_FOUND` for an order is also what a token of another account answers, which is why it stays pending.
- A 43 character idempotency key is within the limit of both the payment link call and the refund call (the shortest
  limit known is 45), and a `reason` of up to 64 characters is accepted.
- An unknown order answers HTTP 404 with the error code `NOT_FOUND`.
- Square keeps an idempotency key long enough for an ordinary retry.
- The currencies listed take the ISO 4217 minor unit of their number of decimals (`JPY` has none).

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable
SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

The plugin icon is the official Square app icon, unaltered, a square PNG (`assets/icon.png`). The cover and the screenshots
show the official Square logo, unaltered: the black version on the light screenshots, and the official white version on the
dark cover and hero. The logo comes from Square's logo page, https://squareup.com/us/en/logo (the file `Square_Logo.zip`, `Square_Logo_2025_Black.svg` and
`Square_Logo_2025_White.svg`). The Square name and logo belong to Block, Inc. and
are used here only to identify the service this plugin connects to; they are not licensed under this repository's
license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the
repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
