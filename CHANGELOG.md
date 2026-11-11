# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Square payment gateway plugin published by Innovayse, built against `Hostpanel.Sdk` 3.5.0, manifest version 2.
- Payments through Square payment links of the Checkout API on Square's hosted checkout page. The payer is redirected only to a Square address of the
  active mode, and the id of the order Square creates for the link is the gateway order id. A retry of the same request carries the same idempotency key.
- A status read through the order and its payment. An order is `Paid` only when it is the order that was asked for, is completed, was paid by one
  completed payment of that order, and the payment has a known currency and a positive whole amount; otherwise it is pending and a warning is logged.
  A cancelled order is declined, and so is an order Square reports as not found. Every other refusal and every outage is raised.
- Full and partial refunds of a paid payment through the Refunds API, safe to retry: the host's refund id is the idempotency key, and the refunded total
  of the payment is read first, so a refund that Square's total already covers is not sent again. A total that cannot be read raises and sends nothing.
- Separate sandbox and production settings: each mode has its own access token and location, its own host, and nothing is borrowed from the other mode.
  An empty mode means the sandbox, any other value than `sandbox` or `production` is refused before any call, and a malformed token is refused too.
  An order unknown in the current mode but known in the other mode is raised as a mode mismatch.
- Settings with English, Russian and Armenian texts: mode, sandbox and production access tokens (secrets) and locations, and the currency.
- No webhook and no external origin: the SDK gives a callback no way to settle a payment, so settlement is the host's polling of the status.
- Amounts are whole minor units end to end; nothing is converted or rounded.
- The plugin icon, the cover and the screenshots show the official Square logo from Square's logo page, unaltered.
- Marketplace listing: a cover and three screenshots of 1600 by 1000 pixels in `screenshots/`, with their SVG sources in `design/`, shipped in the package.
  `PluginListingTests` pins the tags, the images and their size.
- Unit tests over a fake HTTP handler, a layer architecture test, the house rules in `rules/`, `ci.yml` and a signed `release.yml`.
