# PayU payment plugin for Hostpanel

A `Payment` plugin (issue innovayse/hostpanel#1091) for the **PayU India hosted checkout**. It lives in its own
repository, is built on the public `Hostpanel.Sdk` package (3.19.0) and is not added to the host. The operator guide is
[docs/payments/payu.md](docs/payments/payu.md).

| Path | What it is |
|---|---|
| `src/Innovayse.Plugins.PayU/plugin.json` | Manifest: id `payu`, type `Payment`, capability `endpoints`, callbacks `POST /return` and `POST /webhook`, secret settings `merchantKey` and `salt`, `region`, `environment`. |
| `src/Innovayse.Plugins.PayU` | The plugin (net8.0). `PayUPaymentPlugin` implements `IPaymentPlugin` and `IPluginEndpoints`. |
| `tests/Innovayse.Plugins.PayU.Tests` | xUnit tests against a loopback `StubHttpServer` with reply bodies from the PayU docs. |

## Contract mapping

| SDK member | PayU |
|---|---|
| `CreatePaymentAsync` | `PaymentSessionKind.FormPost` to `https://{test,secure}.payu.in/_payment`, `txnid` = order number, `surl` = `furl` = `{CallbackBaseUrl}/return`. |
| `GetStatusAsync` | `verify_payment` (`postservice.php?form=2`). `success`+`captured` → Paid; `failure` → Declined; anything else, unreachable or unverifiable → Pending. |
| `StartRefundAsync` / `GetRefundStateAsync` | Start as `RefundAsync` and answer pending; read progress with `check_action_status_txnid`, `var1` = refund request id. |
| `RefundAsync(RefundInstruction)` | `cancel_refund_transaction` with `var1` = `mihpayid`, `var2` = token derived from `RefundId`, `var3` = amount. |
| `AcceptsCurrency` | `356` (INR) only. |
| Callbacks | Reverse hash checked in constant time, then `IPluginHostPaymentApi.RequestOrderReadAsync`; never marks paid itself. |

## Vendor sources (fetched 2026-12-02)

- Hash formulas (request, reverse/response, additional charges): https://docs.payu.in/docs/generate-hash-merchant-hosted
- Verify Payment API: https://docs.payu.in/reference/verify_payment_api
- Refund API (`cancel_refund_transaction`, token ≤ 23 chars, "token already used" on repeat): https://docs.payu.in/reference/refund_transaction_api
- Payment states (`status` / `unmappedstatus`): https://docs.payu.in/docs/payment-state-explanations
- Hosted checkout endpoints (`test.payu.in/_payment`, `secure.payu.in/_payment`): https://docs.payu.in/docs/integrate-with-s2s-for-cards-classic-integration

## Unverified: check before going live

- **Command API path.** The docs show both `postservice.php?form=2` and `postservice?form=2`. The plugin uses `.php`.
- **Webhook payload.** The PayU webhooks page shows no fields. The plugin assumes the webhook is a form post with the
  same fields and reverse hash as the `surl`/`furl` post. If PayU sends JSON, `/webhook` refuses it (400), and the
  payment still settles through the return and the host's reconciliation.
- **Duplicate `txnid`.** The plugin assumes PayU refuses a second payment under a `txnid` it already charged. The docs
  say this, but it has not been tested. If it does not hold, a double charge can be undone by a refund, and the invoice
  is still settled only once.
- **`Not Found` handling.** Before the payer submits the checkout, `verify_payment` answers `Not Found`. The plugin
  reports this as Pending, not Declined, and relies on the host's session expiry.
- **Field limits.** `productinfo` is cut to 100 characters, `firstname` to 60, `phone` to 20 and `txnid` to 25. These
  limits are taken from common PayU guidance, not from a single authoritative table.
- **Firstname fallback.** PayU requires `firstname`. When the host has no payer name, the plugin sends `Customer`. The
  plugin refuses to start a payment without a valid payer e-mail.
- **Not run.** Nothing here has been built or tested yet, and nothing has been run against `test.payu.in`.

## Host requirement

The plugin needs Hostpanel **0.12.0** or later (`minHostVersion`), the first host release that ships
`Hostpanel.Sdk` 3.19.0 according to the SDK's `PluginSdkHostReleases` table. The SDK is pinned to exactly 3.19.0 in
`Directory.Packages.props`; moving the pin means moving `minHostVersion` with it.

## Settings

Configured on the Integrations page after installing the plugin. The full operator guide is
[docs/payments/payu.md](docs/payments/payu.md).

| Key | Type | Required | Meaning |
|---|---|---|---|
| `merchantKey` | secret | yes | The PayU merchant key. |
| `salt` | secret | yes | The PayU merchant salt that signs requests and callbacks. |
| `region` | select: `india` | yes | PayU India (PayU Hub, INR); default `india`. |
| `environment` | select: `test`, `live` | yes | `test` (test.payu.in) or live; default `test`. |

## Testing status

Tested against vendor test environment: not yet.

The unit tests run the plugin against a local stub of the PayU API. Before the first live use, run through the
assumptions listed above and in the operator guide on a PayU test account.

## Marketplace listing

The cover and three screenshots are in `screenshots/` (1600 by 1000, WebP) and ship in the package; their editable SVG
sources are in `design/`. They are mockups of this plugin's own screens with generic example data only.

## Brand assets

The plugin icon, the cover and the screenshots show the official PayU logo, unaltered: the file that corporate.payu.com, the website of PayU, serves as its own logo
(`https://corporate.payu.com/wp-content/themes/global-website/assets/img/PAYU_dark_green.svg`). The logo was taken from that file. The icon is that file with only `role="img"`, a `<title>` added to the root. The design
sources in `design/` use its path data character for character inside a group whose `transform` only sets position
and size, and the cover and the screenshots are rendered from them at 1600 by 1000. `BrandAssetsTests` pins the path
data. The PayU name and logo belong to PayU and are used here only to identify the service this plugin connects
to; they are not licensed under this repository's license.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the
repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

CI (`.github/workflows/ci.yml`) builds, tests and stages the unsigned package on every pull request. Releases are made
only by a maintainer by pushing a `vX.Y.Z` tag: `.github/workflows/release.yml` builds, tests, packs, signs the package
with the `PLUGIN_SIGNING_KEY` secret of the protected `release` environment, attaches the zip to the GitHub release
and uploads it to the marketplace, as described in [rules/plugin.md](rules/plugin.md).

License: proprietary, all rights reserved by Innovayse (see `LICENSE`).
