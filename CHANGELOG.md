# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- PayU India hosted checkout (form post), payment status through `verify_payment`, full and partial refunds through
  `cancel_refund_transaction`, and the signed return and webhook callbacks.
- Built on `Hostpanel.Sdk` 3.19.0, manifest version 2, for host 0.12.0 or later. Not yet tested against the vendor's test environment.
- Refunds are queued at PayU, so the plugin implements `IPaymentRefundStatePlugin` (SDK 3.19.0): a refund starts as pending and
  is read through `check_action_status_txnid` until PayU reports it succeeded or failed.
- A payment or refund whose `Currency` (SDK 3.19.0) is not 356 (INR) is refused before PayU is called.
- An order number with a trailing line break is no longer accepted as a PayU transaction id.
