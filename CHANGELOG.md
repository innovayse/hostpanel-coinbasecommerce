# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

A minor release; `minHostVersion` is now 0.12.0 and the SDK moves from 3.11.0 to 3.19.0.

### Added

- Multi-currency. `AcceptsCurrency` accepts every currency of the list, a checkout is created in the invoice currency the host sends in `PaymentInstruction.Currency`, and a refund is asked in `RefundInstruction.Currency`. The `currency` setting is only the fallback for a host that sends none. A currency outside the list is refused before anything is sent to Coinbase.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0, the manifest names it in `sdkPackageVersion`, and `minHostVersion` is 0.12.0, the first host release that ships it.
- A status read takes the currency from the checkout itself: it must be a currency of the list, and it is the currency reported to the host, which refuses a payment in any currency but the invoice's. Before, the checkout had to be in the configured currency.
- The `currency` setting texts, and the README, now describe it as the fallback currency.
- The README records which SDK 3.19.0 additions the plugin uses and why `Reversed`, the failure reason and the refund state capability do not apply to this vendor.

## [1.3.2] - 2026-11-25

### Fixed

- `minHostVersion` is now 0.10.0, the first host that ships `Hostpanel.Sdk` 3.11.0, so the marketplace accepts the
  package and an older host is not offered a plugin it cannot load.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at
  small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

A minor release; `minHostVersion` stays 0.8.0 and the SDK stays at 3.11.0.

### Added

- An optional webhook. The plugin declares the `endpoints` capability and one public callback route, `POST /webhook`, and a new optional secret setting `webhook_secret` (in English, Russian and Armenian). A request is acted on only when its `X-Webhook-Signature` header carries a timestamp within five minutes and a `v0` digest that is the HMAC SHA-256 of the timestamp, a period and the raw body keyed with the secret, compared in constant time. A verified event only asks the host to read the checkout (`IPluginHostPaymentApi.RequestOrderReadAsync`); it never marks anything paid, and a host without that call keeps polling. A webhook without a saved secret, with a bad or old signature, or with a body over 64 KiB is refused and logs nothing but the fact. A subscription is created at Coinbase, so the plugin sends no callback address to Coinbase.
- The checkout now expires when the invoice falls due. A due date that is still ahead is sent as `expiresAt` in UTC, and a missing or past due date sends none, so Coinbase keeps its default of 24 hours.

### Changed

- The README no longer says the plugin has no webhook, and records which SDK 3.11.0 additions the plugin uses and why the others do not apply to this vendor.

## [1.2.0] - 2026-11-21

A minor release; `minHostVersion` is now 0.8.0 and the SDK moves from 3.7.0 to 3.11.0.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0. The plugin uses `PluginMoney` from the SDK, and it no longer overrides the old `RefundAsync(string, long, CancellationToken)`, which only the SDK 3.11.0 gives a default body. On a host with an older SDK that member is abstract, so the plugin would fail to load.
- Checkout and refund amounts are written and read with `PluginMoney` of the SDK. The plugin's own amount conversion and the minor unit digits of its currency list are removed, so the digits of a currency now come from the SDK. The currency list stays, because it is the list offered in the manifest, and it keeps the numeric code the host sends. An amount text with extra fraction digits that are all zero, such as `5.000`, now reads as the same amount.
- The old `RefundAsync(string, long, CancellationToken)` override is removed, because it only refused. The SDK now gives that overload a default body that refuses too. `RefundAsync(RefundInstruction, CancellationToken)` is unchanged.

## [1.1.0] - 2026-11-20

A minor release; `minHostVersion` is unchanged and the SDK stays at 3.7.0.

### Added

- Cancel (`IPaymentCancelPlugin`): an open checkout is deactivated with `POST /api/v1/checkouts/{id}/deactivate`, so a
  payer who still has its page open can no longer pay an invoice the host settled another way. The checkout is read
  first. A deactivated, expired or failed checkout answers already cancelled without a call, a checkout that is being
  paid or was paid answers not cancellable and is never touched, and a refused deactivation is read again before it is
  believed. A checkout of the other environment is raised as a mode mismatch, as for a status read.
- Test Connection (`IPluginStatus`): one signed `GET /api/v1/checkouts` in the mode of the plugin. A rejected key or an
  outage is unavailable, a missing or malformed setting is unavailable without a call, and a currency the plugin cannot
  price in is degraded.

### Changed

- The name, the description and the README say plainly that the plugin calls the Checkouts API of Coinbase Business,
  the successor of the Commerce charges API, and that the older Commerce API is not used. The plugin id and the setting
  keys are unchanged.
- The README no longer says there is no cancel operation.

### Tests

- The cancel outcomes for every checkout status, the read again after a refusal, the mode mismatch, the answer for
  another checkout and the id check; the status report for every health; the signed deactivate and key check calls and
  their paths.

## [1.0.1]

### Changed

- The refunded total fails closed when the original amount of the checkout cannot be read: a refund of a checkout in the
  configured currency whose `fiatAmount` is missing or does not read exactly is refused as amounts unreadable before
  anything is sent, and a test covers each unreadable spelling.
- Built on `Hostpanel.Sdk` 3.7.0.
- The HTTP steps go through the SDK `PluginHttp`: the bounded read of an answer, the check of where it came from, the 30 second deadline on the injected clock and the wrapping of a refused or dropped connection. The plugin's own copies of these steps are removed. The plugin keeps its own error type, to which every fault is mapped in one place. The warning for a call that could not be reached now names the fault, `Transport`, instead of the exception type.
- The tests use the SDK `PluginHttpContract` to check that the client does not follow a redirect.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Coinbase Commerce payment gateway plugin published by Innovayse, built against `Hostpanel.Sdk` 3.5.0, manifest version 2, on the Checkouts API of Coinbase Business, the successor of the Commerce charges API.
- Payments through a hosted checkout priced in the invoice currency, which Coinbase converts to USDC. The order number is the metadata reference and, hashed, the idempotency key, so a retry of an attempt creates no second checkout. The payer is redirected only to an `https` address on `payments.coinbase.com`, a checkout that reports no original amount or currency, or another one than asked for, is refused, and the return address must be an absolute `https` address.
- A status read of the checkout. A payment is `Paid` only when the checkout is completed and the answer checks out: it is the checkout that was asked for, its original currency equals the configured currency exactly and its original amount is a positive amount read exactly. A partially refunded checkout is `Paid` for the net amount, the original amount less the refunds that have not failed, so the host refuses a short payment. A refunded checkout is `Declined` with a warning, because the host may still hold the credit and needs a look. Anything else that says paid is `Pending` and logs a warning. Expired, deactivated and failed checkouts are `Declined`; open, processing and unknown statuses are `Pending`. A status word matches one documented spelling exactly, case included, from one table, and the raw status handed to the host is the name of the status read.
- Only a checkout Coinbase does not know in either environment is `Declined`. Every refusal, rate limit, outage and timeout is raised, so the host asks again. A checkout found only in the other environment is raised as a mode mismatch.
- Full and partial refunds of a checkout whose money was received (completed, partially refunded or refunded, so a retry of a refund that already succeeded still finds it), safe to retry: the host's refund id is the idempotency key and, inside the reason, the mark of the refund, a retry looks the mark up among the refunds of the checkout, and a refund is not sent when the refunds made so far cannot be read exactly or already cover it with no earlier refund to answer. The overload without a host refund id is refused.
- Typed failures: `CoinbaseCommerceApiException` carries a kind (timeout, transport, unreadable answer, answer too large, answer from another address, not found, rate limited, server error, refused) and keeps no inner exception, and `CoinbaseCommerceRefusalException` carries a kind for every refusal the plugin makes itself. The error type in a message is bounded to the twelve documented types. The 30 second timeout of a call and the life of each signed token run on a `TimeProvider`.
- Authentication with a bearer token signed by the plugin for each call with an ECDSA P-256 API key, sent only in the `Authorization` header and never logged or reported.
- Typed settings: mode (sandbox or live, with English, Russian and Armenian labels), API key name, API key private key (a secret, which may be pasted on one line), and currency, with English, Russian and Armenian texts. The currency code never throws while the host lists gateways.
- Answers are read up to 1 MiB and only over `https` from `business.coinbase.com`.
- No webhook and no external origin: the SDK gives a callback no way to settle a payment, so settlement is the host's polling of the status.
- The plugin icon, the cover and the screenshots show the official Coinbase wordmark, taken unaltered from the logo download of the Coinbase press page (only a role and a title are added to the icon). The cover and screenshots are in `screenshots/`, with their SVG sources in `design/`, shipped in the package.
- Unit tests over a fake HTTP handler and a fake clock, a layer architecture test, the house rules in `rules/`, `ci.yml` and a signed `release.yml`.
