# Hostpanel Square plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. Clients pay an invoice on Square's own
hosted checkout page; the plugin reports the state of the payment to the host and refunds a paid one on request. It is an external plugin: a separate .NET
class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `square`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: Square Checkout API, Orders API, Payments API and Refunds API, `https://connect.squareup.com` in production and `https://connect.squareupsandbox.com` in the sandbox, version `2024-10-17` in the `Square-Version` header.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Host operation | Square API | Notes |
|---|---|---|
| Start a payment | `POST /v2/online-checkout/payment-links` | One payment link with a quick pay item: the name is the invoice text (else the order number, cut to 255 characters), the price is the amount in minor units and the currency, the location is the one of the active mode, the return address is `checkout_options.redirect_url`, and the order number is the `payment_note`. The id of the order Square creates for the link is the gateway order id, and the payer is sent to the link's `url`. Only a Square address of the active mode is ever returned to the host (production: `square.link`, `square.site`, `squareup.com`; sandbox: `square.link`, `squareupsandbox.com`, each with their subdomains). The return address must be an absolute `https` address. The `idempotency_key` is a digest of the order number, amount, currency, location, return address and description, so a retry cannot create a second link and a changed request never meets Square's refusal of a key reused for other content. |
| Read the status | `GET /v2/orders/{id}`, then `GET /v2/payments/{id}` | `Paid` only when the answer is the order that was asked for, is `COMPLETED`, was paid by exactly one tender that names a payment, and that payment is `COMPLETED`, settles that order, has a currency the plugin knows and a positive whole amount. The reported transaction is the payment id, the amount is the payment's `amount_money` (tips excluded). Anything else that says completed is `Pending` and logs a warning, so it credits nothing. Open, draft and unknown states are `Pending`. A `CANCELED` order is `Declined`. An order Square reports with HTTP 404 and the code `NOT_FOUND` is `Declined`, unless the access token of the other mode is saved and knows the order: then the plugin raises a clear mode mismatch error. Every other refusal (400, 401, 403, 429), a 404 without that code and an outage are raised, never read as a state, so the host asks again. |
| Refund | `GET` order, `GET` payment, then `POST /v2/refunds` | Full or partial, in the payment's currency, only for an order proven paid as above. The `idempotency_key` is a digest of the host's refund id, so a retry returns the first refund. Because Square forgets a key after a while, the payment's `refunded_money` is read first: when it already covers the host's earlier refunds plus this amount, the refund happened before, nothing is sent and the payment id is answered as the reference. A refunded total that is present but not a whole non-negative amount in the payment's currency raises and sends nothing. A refund that is `REJECTED`, `FAILED` or of an unknown status, or without an id, is raised, never reported as done. `PENDING` and `COMPLETED` are accepted. The overload without a refund id gets a fresh key every time and does not consult the total. |

Amounts: Square takes and reports whole minor units (cents, and whole yen), the same unit the host uses, so nothing is converted or rounded. An amount in an answer that
is not a whole number is a failure.

## Settings

Configured on the Integrations page after installing the plugin. The sandbox and production settings are separate: a mode uses only its own token and location.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `production` | yes | Which environment is used. An empty value means the sandbox; any other value is refused before any call, so a typo cannot reach live money. |
| `sandbox_access_token` | secret | for sandbox mode | The sandbox access token from the Square Developer Dashboard. Stored encrypted by the host and never logged. |
| `sandbox_location_id` | text | for sandbox mode | The sandbox location payments are taken at. |
| `production_access_token` | secret | for production mode | The production access token. |
| `production_location_id` | text | for production mode | The production location payments are taken at. |
| `currency` | select: AUD, CAD, EUR, GBP, JPY, USD | yes | The one currency the plugin charges in; it must be the currency of the Square account. The host offers Square only for invoices in this currency. |

A token is trimmed before it is used, and one that holds anything a bearer header cannot carry (a space, a line break, a non-ASCII letter) is refused before any call, without being repeated in the message. The token of the inactive mode may stay empty, but when it is saved the plugin uses it for one extra look, to tell an order made in the other mode from one that does not exist.

## No webhook

The plugin has no webhook route and declares no external origin. The SDK gives a callback no way to settle a payment, so such an endpoint would only cost a call to Square for every anonymous request and change nothing. Payments settle through `GetStatusAsync`, which the host's reconciliation polls and which always reads Square's own state.

## Assumptions to verify in the sandbox

These follow Square's published API and have not been run against Square from this repository, because the tests never reach the network:

- The create-payment-link answer carries `payment_link.order_id` and `payment_link.url`, and the checkout page of the `url` is on the domains listed above; an address on any other domain is refused and the payment fails.
- An order created by a payment link moves to `COMPLETED` once it is paid, and its `tenders` hold one entry with the `payment_id` of the payment.
- A payment answer has no `refunded_money` while nothing is refunded, and `refunded_money` counts a refund that is still `PENDING`. If it does not, a retry after Square forgot the idempotency key could send the refund again.
- `Square-Version: 2024-10-17` is accepted for all five calls.
- A 43 character idempotency key is within the limit of both the payment link call and the refund call (the shortest limit known is 45).
- An unknown order answers HTTP 404 with the error code `NOT_FOUND`.
- Square keeps an idempotency key long enough for an ordinary retry, so that a refund answered with its reference twice is the same refund.
- The currencies listed take the ISO 4217 minor unit of their number of decimals (`JPY` has none).
- A refund that was skipped because the total covered it answers the payment id, not the Square refund id, because the total does not say which refund it was.

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

The plugin icon, the cover and the screenshots show the official Square logo, unaltered: the black version in the icon and on the light screenshots, and the official white version on the dark cover and hero. It comes from Square's logo page, https://squareup.com/us/en/logo (the file `Square_Logo.zip`, `Square_Logo_2025_Black.svg` and `Square_Logo_2025_White.svg`); the icon adds only a role and a title. The Square name and logo belong to Block, Inc. and are used here only to identify the service this plugin connects to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md).
