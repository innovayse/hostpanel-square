# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.5.0]

### Added

- The payment link is made for an `order` instead of a quick pay item: the order number is the order's `reference_id` and the invoice lines the host sends (`PaymentInstruction.Lines`) are its `line_items` whenever they add up exactly to the amount, otherwise one line carries the whole amount.
- Four optional settings, `accept_apple_pay`, `accept_google_pay`, `accept_cash_app_pay` and `accept_afterpay_clearpay`, for `checkout_options.accepted_payment_methods`. A setting left empty is not sent.
- An order paid with several tenders (for example a gift card and a card) is now paid when every payment is completed and in one currency, with the sum of the amounts and the payment ids joined with `+` as the transaction. Before, it stayed pending although money was taken. Such an order is not refunded by one refund: it is refused and its payments are refunded in the Square dashboard.
- A paid order is checked against the disputes of the location: a payment whose dispute was lost or accepted is reported as `Reversed` (SDK 3.19.0). The webhook accepts `dispute.created` and `dispute.state.updated`, resolves the order of the disputed payment and asks the host to read it. A token without the permission to read disputes leaves the order paid and logs a warning.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0 and `minHostVersion` is 0.12.0, the first host release that handles the `Reversed` state.
- The `Square-Version` header is raised from `2024-10-17` to `2026-11-18`.
- Existing payment links stay valid; the idempotency key of a new link now also covers the lines and the wallet settings.

### Not done

- Cards on file for renewals (`IStoredCredentialPlugin`) needs SDK members that 3.19.0 does not have (the callback base URL and a structured client token for `BeginSaveMethodAsync`, and a way for `CompleteSaveMethodAsync` to receive the Web Payments SDK token), so it is not part of this release.

## [1.4.0]

### Added

- A webhook callback route (`POST /webhook`, capability `endpoints`). A notification is accepted only when its `x-square-hmacsha256-signature` header is the base64 HMAC-SHA256 of the notification URL and the raw body keyed with the signature key of the subscription, compared in constant time. It never settles a payment: an order or payment event only asks the host to read that order now, and the host then reads Square's own state. A wrong or missing signature is answered with 403, an unreadable body with 400, and a missing key or URL with 503. Four new settings hold the signature key and the notification URL of each mode.

## [1.3.2]

### Fixed

- The minimum host version is now 0.10.0, the first Hostpanel release that ships Hostpanel.Sdk 3.11.0, which this plugin is built on. The marketplace refused the package with a lower minimum, because an older host would be offered a package it cannot load.

## [1.3.1]

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0]

### Added

- A refund uses the payment id the host passes in `RefundInstruction.TransactionId`, the transaction this plugin reported when the payment became paid. Only the payment is read then, with one call, and the order is not. The payment must be completed and must settle the order named in the instruction, so a wrong id can never refund another order. Without a payment id the order is read first, as before. The retry check by the refunded total and the key made from the refund id are unchanged.

## [1.2.0]

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0. `minHostVersion` is now 0.8.0, the first host release that ships that SDK, because the plugin no longer overrides the old `RefundAsync` overload, and its default body exists only from SDK 3.11.0. On an older host that member is abstract and the plugin would not load.
- The overload of `RefundAsync` that carries no refund id is no longer overridden. The SDK's default refuses it with a `NotSupportedException`, as the plugin did. The refusal now has the SDK's default message and is thrown on the call instead of being returned as a faulted task; a host that awaits the call gets the same result.
- Square takes a whole number of minor units, as the host does, so the plugin has no minor unit table or decimal text conversion to replace with the SDK's `PluginMoney`. The list of currencies it offers stays in the plugin.

## [1.1.0]

The version in `plugin.json` and the project is 1.1.0. The plugin is still built against `Hostpanel.Sdk` 3.7.0.

### Added

- `IPluginStatus`: the Test Connection button reads the location of the settings with the saved token. A rejected token, a location Square does not know or that is not active, and a currency setting that differs from the currency of the location are unavailable; a location that does not list card processing is degraded. A missing or wrong setting is named. The detail holds the mode and never a token or a body.
- `IPaymentCancelPlugin`: an order that is still open, or still a draft because the buyer has not opened the payment link, with nothing paid on it is cancelled with the update order call, at the version that was read and under a key made from the order and its version, so an old payment link no longer pays an invoice that was cancelled. A paid order, one with a tender and one of a state the plugin does not know are not cancellable, a repeat answers already cancelled, and an answer that does not show the order cancelled is refused.
- The e-mail address of the payer, `PaymentInstruction.PayerEmail`, prefills the checkout page as `pre_populated_data.buyer_email` when the host knows one and it can be sent as it is.
- The new optional `merchant_support_email` setting is sent as `checkout_options.merchant_support_email`. A value that is not an address is refused before any call. Both addresses are part of the idempotency key of the link, so a changed address never meets Square's refusal of a reused key.
- Order states `OPEN`, `DRAFT` and `CANCELED` and location status `ACTIVE` are read by their exact words.

### Changed

- The failures that were a plain `InvalidOperationException` thrown from the gateway are typed: `SquareRefusalException` carries a `SquareRefusalKind` (setting missing, mode invalid, token invalid, unsupported currency, mode mismatch, order not paid, refunded total unreadable, refund not found, refund not accepted, refund without id, cancel not accepted, e-mail setting invalid) and writes the sentence of each kind once. It still derives from `InvalidOperationException`, and the sentences are the ones the gateway wrote before.
- The failure exceptions live in one layer, `Domain/Exceptions`: `SquareApiException` moved there from `Infrastructure/Exceptions`. An architecture test keeps every exception of the plugin in that namespace.
- An order Square does not know (404 with the code `NOT_FOUND`) now stays pending and logs a warning, where it was declined. A rotated or wrong token answers the same, and the host cannot undo a decline. The mode mismatch check is unchanged.
- A canceled order is now declined instead of pending, because a canceled order is never paid. A draft or open order stays pending.
- The labels of the mode select are locale keys in English, Russian and Armenian.
- `rules/plugin.md` states that the manifest `sdkVersion` is the manifest format version the host accepts and not the version of the SDK package.

## [1.0.1] - 2026-11-12

### Changed

- Every call to Square now goes through `Hostpanel.Sdk` 3.7.0 `PluginHttp`: it sends with a deadline, checks that the
  answer came from the host that was called and reads the body with a size limit of 1 MiB. The hand written bounded
  body read, final host check and deadline are gone. A fault of those steps is mapped to the plugin's failure kind in
  one place. The warning of a transport failure no longer names the exception type.
- The `Hostpanel.Sdk` pin is raised from 3.5.0 to 3.7.0.
- The client logs and builds every failure exception in one place: the transport failure goes through the same step as
  the other kinds. An unreadable body is thrown from inside the JSON catch.
- The exception tests use a real refusal, and the rate limit and server fault kinds, instead of a refusal carrying a
  429 or a 502.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Square payment gateway plugin published by Innovayse, built against `Hostpanel.Sdk` 3.5.0, manifest version 2.
- Payments through Square payment links of the Checkout API on Square's hosted checkout page. The id of the order
  Square creates for the link is the gateway order id. A retry of the same request carries the same idempotency key.
- The payer is redirected only to a Square address of the active mode: `sandbox.square.link` and `squareupsandbox.com`
  in the sandbox, `square.link`, `square.site` and `squareup.com` in production. An address of the other mode is
  refused.
- A status read through the order and its payment. An order is `Paid` only when it is the order that was asked for, is
  completed, was paid by one completed payment of that order, and the payment has a known currency and a positive whole
  amount; otherwise it is pending and a warning is logged. A canceled order is pending, never declined. Only an order
  Square reports as not found is declined. Every other refusal and every outage is raised.
- Full and partial refunds of a paid payment through the Refunds API, safe to retry: the host's refund id is the
  idempotency key and the reason of the refund. The refunded total of the payment is read first; when it already covers
  the refund, nothing is sent and the id of the refund made for that refund id is found among the payment's refunds. A
  total that cannot be read, or a covered refund that cannot be found, raises and sends nothing.
- The refund overload without a refund id always throws `NotSupportedException`, because it could not be made safe to
  repeat.
- Separate sandbox and production settings: each mode has its own access token and location, its own host, and nothing
  is borrowed from the other mode. An empty mode means the sandbox, any other value than `sandbox` or `production` is
  refused before any call, and a malformed token is refused too. An order unknown in the current mode but known in the
  other mode is raised as a mode mismatch.
- Settings with English, Russian and Armenian texts: mode, sandbox and production access tokens (secrets) and
  locations, and the currency.
- No webhook and no external origin: the SDK gives a callback no way to settle a payment, so settlement is the host's
  polling of the status.
- Amounts are whole minor units end to end; nothing is converted or rounded. Answers are read up to 1 MiB, and an error
  code that is not shaped like a code is never put in a message or a log.
- The plugin icon, the cover and the screenshots show the official Square logo from Square's logo page, unaltered; the
  icon adds only a role and a title.
- Marketplace listing: a cover and three screenshots of 1600 by 1000 pixels in `screenshots/`, with their SVG sources
  in `design/`, shipped in the package. `PluginListingTests` pins the tags, the images and their size.
- Unit tests over a fake HTTP handler, a layer architecture test, the house rules in `rules/`, `ci.yml` and a signed
  `release.yml`.
