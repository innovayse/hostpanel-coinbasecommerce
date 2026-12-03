# Hostpanel Coinbase Commerce plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Discord](https://discord.gg/NfqTkyTgD)

**Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse. It is called Coinbase Commerce for the product it replaces, but it calls the Checkouts API of Coinbase Business, the name the vendor uses today for the hosted checkouts; the older Commerce charges API is not used. Clients pay an invoice in crypto on Coinbase's own hosted payment page, priced in the invoice currency; the plugin reports the state of the payment to the host and refunds a paid payment on request. It is an external plugin: a separate .NET class library that references only the published `Hostpanel.Sdk` package.

- Plugin id: `coinbasecommerce`, type `Payment`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- API: the Checkouts API of Coinbase Business, on `https://business.coinbase.com/api/v1/checkouts` (live) and `https://business.coinbase.com/sandbox/api/v1/checkouts` (sandbox).
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## Why the Checkouts API

The original Commerce Charge API (`POST https://api.commerce.coinbase.com/charges`) is the older product. Coinbase's own migration guide recommends the Checkouts API as its replacement, the Commerce documentation pages are gone from the current developer documentation, and the Commerce host did not answer when this plugin was written. The Checkouts API does the same job: the server creates a hosted checkout for a fiat amount, reads it back by id with its status, and needs no webhook. It also documents a refund call, which the Charge API did not. It needs a Coinbase Business account and an API key of the Coinbase Developer Platform.

## What it does

| Host operation | Checkouts API | Notes |
|---|---|---|
| Start a payment | `POST /api/v1/checkouts` | One checkout with the amount as decimal text (at most two decimals, written exactly from the host's minor units, never rounded), the invoice currency as a fiat code (Coinbase converts it to USDC when the checkout is created), the description (the invoice text, else the order number, cut to 500 characters), the order number as `metadata.reference`, and the return address as `successRedirectUrl` and `failRedirectUrl`. When the invoice has a due date that is still ahead, it is sent as `expiresAt` (RFC 3339, in UTC), so the checkout stops taking payment when the invoice falls due; a due date that is missing or already past sends no `expiresAt`, and Coinbase then applies its own default of 24 hours. The host makes the order number unique per attempt, so it also makes the `X-Idempotency-Key` (a version 4 UUID derived from it by hashing): a retry of the same attempt never creates a second checkout. The checkout id must be 24 lower case hexadecimal characters, the payment page must be an `https` address on `payments.coinbase.com` (default port, no user info; the path is not pinned) before it is handed to the payer, and a checkout that reports another original amount or currency than the one asked for, or leaves either out, is refused. The return address must be an absolute `https` address, the amount above zero and the order number 1 to 100 characters. |
| Read the status | `GET /api/v1/checkouts/{id}` | Only `COMPLETED` is `Paid`, with the checkout id as transaction id and the original amount and currency, which the host compares with the invoice, but only when the answer checks out: it is the checkout that was asked for, its `fiatCurrency` equals the configured currency exactly and its `fiatAmount` reads exactly as a positive amount (no sign, exponent, group separator or third decimal). `PARTIALLY_REFUNDED` is `Paid` for the net amount, the original amount less the refunds that have not failed, so the host refuses it as a short payment; when the refunds cannot be read in the currency or take back everything it is `Pending`. `REFUNDED` is `Declined` and logs a warning, because the host may still hold the credit for the invoice and needs a look. Anything else that says paid is `Pending` and logs a warning, so it credits nothing. `EXPIRED`, `DEACTIVATED` and `FAILED` are `Declined`. `ACTIVE`, `PROCESSING` and any status this plugin does not know are `Pending` (an unknown one also logs a warning). The Checkouts API has no state for a payment that is too small or too late, so such a checkout simply stays `ACTIVE` or `PROCESSING` and is never paid. A status word must equal the spelling Coinbase documents, case included, from one table, so a different case, a list such as `ACTIVE,DEACTIVATED` or a word with a space never reads as a status. The raw status handed to the host is the name of the status the plugin read (`Completed`, `Unknown`), never the text of the answer. A checkout Coinbase does not know (a 404 that names the documented `not_found` error type; any other 404, such as an HTML page of a proxy or an answer with no error type, proves nothing and is raised as a refusal, never declined) is `Declined`, unless it knows it in the other environment: then the plugin raises a mode mismatch refusal, because the checkout was made in the other mode. Every other refusal, a rate limit (429), an outage (5xx), a timeout and an answer that is too large or from another host are raised, never read as a state, so the host asks again. |
| Refund | `GET /api/v1/checkouts/{id}`, then `POST /api/v1/checkouts/{id}/refund` | Full or partial, only for a checkout whose money was received: `COMPLETED`, and also `PARTIALLY_REFUNDED` and `REFUNDED`, so that a retry of a refund that already succeeded still finds its refund and answers its id. The host's refund id becomes the `X-Idempotency-Key` (hashed into a version 4 UUID) and, inside the `reason`, the mark of the refund. A retry first reads the checkout and its refunds, looks the mark up among the refunds that have not failed and answers the id of the refund found, so it cannot refund twice even after Coinbase has forgotten the key; the mark is searched before any amount is read, so a refund that carries no fiat amount does not stop the retry of a refund that already succeeded. The refunds already made are added up in the configured currency (a failed one counts for nothing, any other counts, even one whose status is not understood); when that total minus what the host recorded already covers the amount and no refund carries the mark, a retry cannot be told from a new refund and nothing is sent. A refund made outside the host, for example in the Coinbase dashboard, raises that total without the host recording it, so a later refund can end as a retry that cannot be told from a new refund; the plugin fails closed and sends nothing, and the administrator must check the refunds of the checkout at Coinbase before refunding again. A checkout made in another currency than the configured one, or a refund whose amount cannot be read exactly, stops the refund before anything is sent. The refund Coinbase answers must have an id of 24 lower case hexadecimal characters and be `PENDING` or `COMPLETED`, or the refund is refused. The overload without a host refund id is refused with `NotSupportedException`, because a retry of it could refund twice; the host calls the other one. Coinbase pays a refund back in USDC; the call returns when the refund is accepted, which can be before it is completed. |
| Cancel | `GET /api/v1/checkouts/{id}`, then `POST /api/v1/checkouts/{id}/deactivate` | Only an `ACTIVE` checkout is deactivated (the API documents that only an open checkout can be), so the checkout is read first. `DEACTIVATED`, `EXPIRED` and `FAILED` answer already cancelled without a call, and `PROCESSING`, `COMPLETED`, `REFUNDED`, `PARTIALLY_REFUNDED` and an unknown status answer not cancellable and are never touched. A checkout Coinbase knows in neither environment cannot be paid, so it is already cancelled, and one that exists in the other environment is a mode mismatch refusal, as for a status read. A deactivation Coinbase refuses (which it does for a checkout that is no longer open) is not believed: the checkout is read again, and a payment that began meanwhile answers not cancellable, while a refusal that leaves it open is raised as a refusal of the plugin. A deactivation answered with a checkout that is still open is raised too. The call needs no idempotency key, since a repeat finds the checkout deactivated and answers already cancelled. |
| Test Connection | `GET /api/v1/checkouts` | One authenticated call in the mode of the plugin, see "Test Connection". |

A checkout nobody pays still expires on Coinbase's side, so cancelling is only needed when the host settles an invoice another way while the payer has the page open.

Failures are typed. A call that fails raises `CoinbaseCommerceApiException` (kind: timeout, transport, unreadable answer, answer too large, answer from another address, not found for a 404 that names the documented `not_found` error type, rate limited for 429, server error for 5xx, refused for every other failure status, a 404 without that error type included; the message holds the operation, the kind, the HTTP status and an error type from the documented list of twelve, and nothing else, and the exception keeps no inner exception, so a network error never shows up in a printed exception; a body that breaks while it is read is a transport failure). An answer is read only up to 1 MiB, whatever its status, and only when it comes over `https` from `business.coinbase.com`: the host's HTTP client follows redirects on its own, so the plugin checks the final address of every answer and refuses one that ended elsewhere. The 30 second timeout of a call runs on a `TimeProvider`. A refusal the plugin makes itself raises `CoinbaseCommerceRefusalException` (kind: mode mismatch, not paid, answer for another resource, amounts unreadable, retry ambiguous, missing checkout id, foreign redirect, missing refund id, checkout unknown, refund not accepted, amount mismatch).

Minimum amounts: Coinbase sets a smallest amount for a checkout and for a refund, and the documentation pages read do not state it, so the plugin does not copy a number. A payment or refund below it is refused by Coinbase with a failure status and raised as `CoinbaseCommerceApiException`, and nothing is created. The sandbox caps a refund at 2.00 USD, so test refunds there with an amount of 2.00 or less. Amounts: the host's minor units are written as decimal text, and read back, by `PluginMoney` of the SDK. The currency list is limited to the currencies whose minor unit has two decimals and the whole-unit yen and won, because the Checkouts API takes at most two decimals.

## Test Connection

The plugin reports its own status, so the admin's Test Connection makes one signed `GET /api/v1/checkouts` in the mode of the plugin (no query, so the token names the plain path). A rejected key is unavailable, an outage is unavailable with the safe words of the failure, a missing or malformed setting is unavailable without a call, and a working key with a currency the plugin does not price in is degraded, because the host offers the gateway for no invoice. A working key is healthy and the report names the mode. The message never carries a key, a token or an answer.

## Authentication

Every call carries a bearer token that the plugin signs itself, as the Coinbase Developer Platform documents: a JWT with the algorithm `ES256`, the key name as `kid` and `sub`, the issuer `cdp`, a random `nonce` in the header, a life of two minutes, and a `uri` claim that names the one request it is good for (`GET business.coinbase.com/api/v1/checkouts/{id}`). A new token is signed for each call. The API key goes only into the signature of the token, never into a header, a log line or a message. The plugin signs with an **ECDSA** key on the P-256 curve, which the developer portal offers next to the default Ed25519 algorithm; create the key with the ECDSA algorithm, because the .NET 8 class library has no Ed25519 and an Ed25519 key is refused before any call.

## Settings

Configured on the Integrations page after installing the plugin.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `mode` | select: `sandbox`, `live` | yes | Which environment is called. The two use the same host and the same API keys and differ by the `/sandbox` path segment. An empty value means sandbox; any other value (even `Live` in another case) is refused, so a typo cannot reach real money. The labels are shown in English, Russian and Armenian. |
| `api_key_name` | text | yes | The name of the API key, for example `organizations/{organization-id}/apiKeys/{key-id}`. Visible ASCII, no space, at most 256 characters. |
| `api_key_secret` | secret | yes | The private key of that API key, the PEM text that starts with `-----BEGIN EC PRIVATE KEY-----`. It may be pasted on one line with `\n` in place of each line break. Stored encrypted by the host and never logged. A text that is not the PEM of a P-256 key is refused before any call, and the message does not repeat it. |
| `currency` | select (32 currencies) | yes | The fallback currency, for a host that does not say which currency an invoice is in. Every currency of the list is accepted and each invoice is charged in its own currency (see "Decisions on what the SDK offers"). While the saved currency is one the plugin cannot price in, the gateway reports an empty currency code (it never throws while the host lists gateways), and a payment from a host that names no currency is refused with a message naming the setting. The code must equal the listed code exactly, case included. |
| `webhook_secret` | secret | no | The secret Coinbase returns for a webhook subscription. Empty refuses every webhook, and payments are then recorded by the regular check only. Stored encrypted by the host and never logged. See "Webhook". |

A checkout made in one environment is unknown in the other. The plugin tells such a checkout from one that never existed by asking the other environment with the same key; the key needs no second setting.

## Webhook

The plugin declares no external origin. Payments settle only through `GetStatusAsync`, which the host's reconciliation polls and which always reads Coinbase's own state. A webhook never settles anything: it is a hint that a checkout probably changed, and the plugin answers it by asking the host to read that checkout now (`IPluginHostPaymentApi.RequestOrderReadAsync`), after which the host calls `GetStatusAsync` as usual. A host that does not offer that call simply ignores the hint and keeps polling, so the plugin works the same without it.

The webhook is optional and needs one setup step at Coinbase. A subscription is made at Coinbase (the Coinbase Developer Platform documents `cdp data webhooks subscriptions create`), not by the plugin, so the plugin sends no address to Coinbase. Create a subscription for the checkout events (`checkout.payment.success`, `checkout.payment.failed`, `checkout.payment.expired`, `checkout.refund.success` and `checkout.refund.failed`) with the callback address the panel shows for this plugin as its target URL, and save the secret Coinbase returns for it as `webhook_secret`.

The callback is a public `POST /webhook` route and the plugin checks every request before it acts on it:

- The `X-Webhook-Signature` header must hold the timestamp `t` and the digest `v0`, the hexadecimal HMAC SHA-256 of the timestamp, a period and the raw body, keyed with the secret. A header that repeats a field, a digest that is not 64 hexadecimal characters and a digest that differs are refused, and the digest is compared in constant time. The `v1` digest, which binds chosen headers, is not used, because the plugin does not rely on the host passing any header on but this one.
- A timestamp more than five minutes from the clock of the panel, in either direction, is refused, so a captured request cannot be played back later.
- A body over 64 KiB is refused before anything else is done with it. Without a saved secret every webhook is refused. A refusal answers 403 (or 413 for a large body) and names no reason.
- Only the top level `id` of the body is read, as the checkout id, and only when it is 24 lower case hexadecimal characters. The event type, the status and the amounts are never read or believed. A verified request that names no such id is acknowledged with 200 and dropped, because a failure answer only makes Coinbase send it again.
- No secret, signature or body is written to a log.

Still assumed, to be settled by the first sandbox run: the secret is the signing key as the text Coinbase returns it (the documentation sample passes it to the HMAC unchanged), the `v0` digest is present in the header (the documentation example shows it and recommends it), and the host forwards the `X-Webhook-Signature` header in `PluginCall.Headers`. If any of the three is wrong the webhook is refused and polling keeps settling payments. Until the host acts on `RequestOrderReadAsync` (host issue 1356) the hint is ignored and polling remains the only path.

## What the Coinbase documentation confirms, and what is still assumed

The plugin follows the published documentation of the Checkouts API (overview, create, get and refund pages, the migration guide from Commerce, the sandbox page and the key authentication page, read in November 2026). Nothing has been run against Coinbase from this repository, because the tests never reach the network and no account was used.

Confirmed in the documentation:

- `POST /api/v1/checkouts` takes `amount` (at most two decimals), `currency` (USDC, or a fiat code that is converted to USDC when the checkout is created), `description`, `metadata`, `successRedirectUrl` and `failRedirectUrl` (https only) and an optional `X-Idempotency-Key` that is a version 4 UUID. It answers `201` with `id` (24 hexadecimal characters), `url`, `status`, and, for a fiat checkout, `fiatAmount` and `fiatCurrency`.
- `POST /api/v1/checkouts/{id}/deactivate` takes no body, answers `200` with the checkout (status `DEACTIVATED`), and only an `ACTIVE` checkout can be deactivated; `GET /api/v1/checkouts` lists the checkouts of the key, 20 at a time by default.
- `GET /api/v1/checkouts/{id}` reads a checkout, with its `refunds` when there are any. The status words are `ACTIVE`, `PROCESSING`, `DEACTIVATED`, `EXPIRED`, `COMPLETED`, `FAILED`, `REFUNDED` and `PARTIALLY_REFUNDED`, and Coinbase says to poll until `COMPLETED`, `FAILED`, `EXPIRED` or `DEACTIVATED` and to fulfil only on `COMPLETED`, never on a redirect or an `ACTIVE` read.
- `POST /api/v1/checkouts/{id}/refund` takes `amount`, an optional `currency` (the original fiat currency when omitted) and a `reason` of at most 500 characters, only for a `COMPLETED` or `PARTIALLY_REFUNDED` checkout, and answers the checkout and the refund (`PENDING`, `COMPLETED` or `FAILED`).
- The sandbox is the same API behind `/sandbox`, with the same keys and the same token format.
- An API key with the View scope (`rat#view`) is enough to create, read and refund checkouts; the refund call needs no other scope.
- The error body names an `errorType` from a list of twelve, and every call is limited to a 256 KiB request.
- A 404 on the get and the refund call of a checkout answers the `not_found` error type, as the response examples of the
  Checkouts API specification (`checkouts-spec.yaml`) show. Only that body proves a checkout is missing; any other 404,
  such as the page of a proxy, is a refusal.

Still assumed:

- The top level `id` of a webhook body is the checkout id. The plugin reads nothing else of the body, and no other field is believed.
- The event names used are `checkout.payment.success`, `checkout.payment.failed`, `checkout.payment.expired`, `checkout.refund.success` and `checkout.refund.failed`, as the subscription is created for them. The plugin does not read the event type, so a name that differs only changes which events Coinbase sends.
- `expiresAt` is accepted as an RFC 3339 time in UTC. It is sent only when the invoice due date is in the future, because Coinbase refuses an expiry that is not in the future, and otherwise Coinbase applies its default of 24 hours.
- The `uri` claim of the token is `METHOD host/path` with no query, and for the sandbox the path includes `/sandbox`. The Business authentication page, which is the one for this API, shows this form with the `cdp` issuer and no `aud` claim, so the plugin sends none.
- `fiatAmount` and `fiatCurrency` are present on a checkout made in any fiat currency, USD included. The documentation says they are present "if payment was created with a fiat currency". A checkout without them is never paid by this plugin.
- Every currency on the list is a fiat currency the Checkouts API converts. The documentation names USD, EUR, SGD and GBP "etc." and gives no full list.
- The refunds of a checkout carry their `reason`, `fiatAmount` and `fiatCurrency` when the refund was asked in a fiat currency, so a retry can find its refund by the mark in the reason and add the refunds up.
- The hosted payment page of the sandbox is on `payments.coinbase.com` too, the host of the documentation example for
  the live page, `https://payments.coinbase.com/payment-links/...`. The sandbox page of the documentation only says to
  open the returned checkout URL and names no host. The plugin pins the host and not the path; if the sandbox serves its
  pages elsewhere, the payment is refused as a foreign redirect and the pin has to move. The first sandbox run settles
  it, see "Release checks in the sandbox".
- A checkout of one environment answers 404 in the other.
- A deactivation of a checkout that is not open is answered with a failure status other than a not found. The documentation names 400, 401, 403, 404, 413, 429 and 500 for the call and does not say which one an already deactivated, expired or completed checkout gets, so every refusal is read as "look again" and the checkout is read before the answer is given. The sandbox run in "Release checks in the sandbox" should deactivate a checkout twice and pay one before deactivating it.
- A payment that is too small or too late leaves the checkout `ACTIVE` or `PROCESSING`. The documentation does not describe underpayment, overpayment or a late payment, so the plugin cannot tell them apart and never pays them.
- A crypto refund is paid back to the payer by Coinbase, in USDC, without a step by the merchant. The documentation says the refund call "initiates" a refund and gives it a status, but not how long it takes.
- The idempotency key of a refund is remembered long enough for a retry. The plugin does not rely on it alone: the mark in the reason finds an earlier refund after the key is forgotten.

## Decisions on what the SDK offers

Version 1.3.0 reads the SDK 3.11.0 additions that suit this vendor and leaves out the others, each for a reason:

- `PaymentInstruction.DueAt` is used for the expiry of the checkout (see "What it does").
- `RefundInstruction.TransactionId` is not needed. The refund call is keyed by the checkout id, which is also the transaction id the plugin reports, so reading it would add a second source for one value.
- `PayerEmail`, `PayerName`, `PayerPhone`, `ClientTaxId` and `BillingCountry` are not sent. The create call documents no payer or billing field, and personal data must not go into free-form metadata.
- `Lines` is not sent, because no line item field is documented for a checkout. The description already carries the invoice text.
- `SavedMethod.Kind` and `IStoredCredentialPlugin` do not apply: a hosted checkout has no stored payer method.

Version 1.4.0 moves to SDK 3.19.0 and reads what it adds:

- Multi-currency. `AcceptsCurrency` accepts every currency of the list, a checkout is created in the invoice currency the host sends in `PaymentInstruction.Currency`, and a refund is asked in `RefundInstruction.Currency`; the `currency` setting is only the fallback when the host sends none. A status read takes the currency from the checkout itself, which must be one of the list and is reported to the host, which refuses any currency but the invoice's. A currency outside the list is refused before anything is sent to Coinbase. This also closes the issue item about a multi-value currency setting, which no setting type is needed for any more.
- `GatewayPaymentState.Reversed` and `GatewayPaymentStatus.FailureReason` are not used: the Checkouts API reports no charge-back and no decline code, so there is nothing true to report. A fully refunded checkout stays declined with a warning.
- `IPaymentRefundStatePlugin` is not used: a refund is accepted as `PENDING` or `COMPLETED` and Coinbase pays it back without a step by the merchant, so the existing call and its retry mark already cover it.
- Refunds made outside the panel are already counted: the checkout read returns all its refunds, including those made in the Coinbase dashboard, and the plugin fails closed as described under Refund.

## Release checks in the sandbox

The tests run against a fake HTTP handler and CI has no Coinbase account, so the two checks below cannot run there. A
maintainer runs them by hand before a release, with `mode` set to `sandbox`, and writes the result on the release pull
request. They need a Coinbase Business account and an ECDSA API key. The sandbox page of the Coinbase documentation
describes the setup: the same API keys as live, the `/sandbox` path segment, payments in USDC on the Base Sepolia
testnet from a wallet funded at the CDP faucet, a cap on the amount of a refund (see "Minimum amounts" above) and
sandbox data purged after 30 days.

1. **First sandbox run: the payment page.** Create a payment and take the address the plugin returns for the payer. It
   is the normalised absolute form of the address Coinbase named (`Uri.AbsoluteUri` of the parsed address), not the raw
   text. Open it in a browser and check that it opens the payment page of the checkout. Then read its host: it must be
   `payments.coinbase.com`. If the sandbox serves its pages from another host, create refuses the payment as a foreign
   redirect; move the pin (`CoinbaseCommerceHosts.PaymentPageHost`) and correct the assumption above.
2. **One full pass before a release: create, pay, status, refund.**
   - Create: a payment of a small amount in the configured currency answers a session whose id is a checkout id of 24
     lower case hexadecimal characters. The checkout reports the original `fiatAmount` and `fiatCurrency` that were
     asked for, which is an assumption above.
   - Pay: pay the checkout from a wallet that holds testnet USDC on Base Sepolia.
   - Status: before the payment the status is `Pending`; after it, `Paid` with the checkout id as transaction id and the
     original amount and currency of the invoice.
   - Refund: refund part of the payment, under the sandbox cap, then repeat the call with the same host refund id. The
     repeat must answer the same refund id and create no second refund at Coinbase. Read the checkout and confirm that
     its refund carries the mark in its `reason` and its `fiatAmount` and `fiatCurrency`, which is also an assumption
     above. The status then reads `Paid` for the net amount. Refund the rest: the status reads `Declined` with a warning
     in the log.

A check that fails is fixed, or written down under "Still assumed", before the release.

## Marketplace listing

The cover and three screenshots are in `screenshots/` and ship in the package, each 1600 by 1000 pixels; their editable SVG sources are in `design/`. Only generic example data is shown.

## Brand assets

The plugin icon is the official square Coinbase app icon (512 by 512 pixels, unaltered), so it stays readable at small sizes and on dark backgrounds. The cover and the screenshots show the official Coinbase wordmark, taken unaltered from the logo download of the Coinbase press page, https://www.coinbase.com/en-gb/press (the file `Coinbase_Wordmark.svg` in `coinbase_logos.zip`, linked from the "Brand assets" section). The cover and the screenshots embed the paths and style of that file unchanged and only scale them. The Coinbase name and wordmark belong to their owner and are used here only to identify the service this plugin connects to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Releases are made only by a maintainer, as described in [rules/plugin.md](rules/plugin.md), after the sandbox checks
have passed, see [Release checks in the sandbox](#release-checks-in-the-sandbox).
