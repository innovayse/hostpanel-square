# Hostpanel Square plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are
confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel
documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse.
Clients pay an invoice on Square's own hosted checkout page; the plugin reports the state of the payment to the host and
refunds a paid one on request. It is an external plugin: a separate .NET class library that references only the
published `Hostpanel.Sdk` package.

- Plugin id: `square`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: Square Checkout API, Orders API, Payments API and Refunds API, version `2024-10-17` in the `Square-Version`
  header. Production is `https://connect.squareup.com`, the sandbox is `https://connect.squareupsandbox.com`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

### Start a payment

`POST /v2/online-checkout/payment-links` creates one payment link with a quick pay item.

- The name is the invoice text, else the order number, cut to 255 characters. The price is the amount in minor units
  and the currency. The location is the one of the active mode. The return address is `checkout_options.redirect_url`
  and must be an absolute `https` address. The order number is the `payment_note`.
- The id of the order Square creates for the link is the gateway order id. The payer is sent to the link's `url`.
- Only a Square address of the active mode is ever returned to the host, and the two modes accept different addresses:
  - sandbox: `sandbox.square.link`, and `squareupsandbox.com` with its subdomains;
  - production: `square.link`, and `square.site` and `squareup.com` with their subdomains.
  An address of the other mode, or any other address, fails the payment.
- The `idempotency_key` is a digest of the order number, amount, currency, location, return address and description.
  A retry cannot create a second link, and a changed request never meets Square's refusal of a reused key.

### Read the status

`GET /v2/orders/{id}`, then `GET /v2/payments/{id}` for the one payment of a completed order.

- `Paid` only when the answer is the order that was asked for, is `COMPLETED`, was paid by exactly one tender that names
  a payment, and that payment is `COMPLETED`, settles that order, has a currency the plugin knows and a positive whole
  amount. The transaction is the payment id and the amount is the payment's `amount_money`, tips excluded.
- Anything else that says completed is `Pending` and logs a warning, so it credits nothing.
- Open, draft, canceled and unknown orders are `Pending`. A canceled order is not declined: nothing in this plugin
  rests on a documented guarantee that a canceled Square order can never be paid, and declining is the one answer the
  host cannot take back.
- An order Square reports with HTTP 404 and the code `NOT_FOUND` is `Declined`, unless the access token of the other
  mode is saved and knows the order: then the plugin raises a clear mode mismatch error.
- Every other refusal (400, 401, 403, 429), a 404 without that code and an outage are raised, never read as a state, so
  the host asks again.

### Refund

`GET` order, `GET` payment, then `POST /v2/refunds`. Full or partial, in the payment's currency, only for an order
proven paid as above.

- The `idempotency_key` is a digest of the host's refund id, and the refund's `reason` is the host's refund id itself.
- Because Square forgets a key after a while, the payment's `refunded_money` is read first. When it already covers the
  host's earlier refunds plus this amount, the refund happened before and nothing is sent. The plugin then reads the
  payment's `refund_ids` one by one (`GET /v2/refunds/{id}`) and answers the id of the accepted refund whose reason is
  the host's refund id. When none matches, or a refund cannot be read, the call raises and sends nothing.
- A refunded total that is present but not a whole non-negative amount in the payment's currency raises and sends
  nothing.
- A refund that is `REJECTED`, `FAILED` or of an unknown status, or without an id, is raised, never reported as done.
  `PENDING` and `COMPLETED` are accepted.
- The overload without a refund id (`RefundAsync(string, long)`) always throws `NotSupportedException`: without the id
  a refund could not be told from a repeat of itself. The host calls the overload that carries the id.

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
- `currency` (select AUD, CAD, EUR, GBP, JPY, USD, required): the one currency the plugin charges in; it must be the
  currency of the Square account. The host offers Square only for invoices in this currency.

A token is trimmed before it is used, and one that holds anything a bearer header cannot carry (a space, a line break,
a non-ASCII letter) is refused before any call, without being repeated in the message. Tokens are stored encrypted by
the host and never logged. The token of the inactive mode may stay empty, but when it is saved the plugin uses it for
one extra look, to tell an order made in the other mode from one that does not exist.

## No webhook

The plugin has no webhook route and declares no external origin. The SDK gives a callback no way to settle a payment,
so such an endpoint would only cost a call to Square for every anonymous request and change nothing. Payments settle
through `GetStatusAsync`, which the host's reconciliation polls and which always reads Square's own state.

## Assumptions to verify in the sandbox

These follow Square's published API and have not been run against Square from this repository, because the tests never
reach the network:

- The create-payment-link answer carries `payment_link.order_id` and `payment_link.url`, and the checkout page of the
  `url` is on the hosts listed above for the mode; an address elsewhere is refused and the payment fails.
- An order created by a payment link moves to `COMPLETED` once it is paid, and its `tenders` hold one entry with the
  `payment_id` of the payment.
- A payment answer has no `refunded_money` while nothing is refunded, and `refunded_money` and `refund_ids` count a
  refund that is still `PENDING`. If not, a retry after Square forgot the idempotency key could send the refund again.
- A refund keeps the `reason` it was created with, and `GET /v2/refunds/{id}` returns it.
- `Square-Version: 2024-10-17` is accepted for all calls.
- A 43 character idempotency key is within the limit of both the payment link call and the refund call (the shortest
  limit known is 45), and a `reason` of up to 64 characters is accepted.
- An unknown order answers HTTP 404 with the error code `NOT_FOUND`.
- Square keeps an idempotency key long enough for an ordinary retry.
- The currencies listed take the ISO 4217 minor unit of their number of decimals (`JPY` has none).

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable
SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

The plugin icon, the cover and the screenshots show the official Square logo, unaltered: the black version in the icon
and on the light screenshots, and the official white version on the dark cover and hero. It comes from Square's logo
page, https://squareup.com/us/en/logo (the file `Square_Logo.zip`, `Square_Logo_2025_Black.svg` and
`Square_Logo_2025_White.svg`); the icon adds only a role and a title. The Square name and logo belong to Block, Inc. and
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
