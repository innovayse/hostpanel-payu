# PayU (operator guide)

The PayU plugin takes invoice payments through the **PayU India hosted checkout**. It is a signed plugin package
built on `Hostpanel.Sdk` 3.19.0 and needs host 0.12.0 or later.

> **Test status:** the plugin has **not** been run against the PayU test environment yet. Its unit tests use a local
> stub server with reply bodies taken from the PayU documentation. Run one test payment, one failed payment and one
> partial refund on `test.payu.in` before switching to live.

## Supported regions

| Region | Status | Currency |
|---|---|---|
| India (PayU Hub, `secure.payu.in`) | Supported | INR only |
| Poland / CEE (PayU GPO, OAuth + REST) | Not supported | – |
| Latin America (PayU Latam) | Not supported | – |
| Africa / others | Not supported | – |

Each region is a different PayU platform with its own API and credentials. The region is an operator setting so more
can be added later without changing existing configurations.

## Settings

| Setting | What to enter |
|---|---|
| Merchant key | The key in the PayU dashboard. Stored encrypted. |
| Merchant salt | The salt in the PayU dashboard (the salt v1 used for SHA-512 hashes). Stored encrypted, never logged. |
| Region | `India`. |
| Environment | `Test` (default) or `Live`. Use test keys with Test and live keys with Live. |

## Currency

The plugin accepts only invoices in **INR** (ISO 4217 numeric `356`). Invoices in other currencies are not offered
PayU as a payment method.

## How a payment works

1. The client starts a payment. The plugin returns a signed form that the browser posts to PayU's hosted checkout. The
   invoice's order number is the PayU transaction id (`txnid`).
2. PayU posts the result to the plugin's `/return` callback. The plugin checks the SHA-512 response hash in constant time
   and that the merchant key matches. If either check fails, the callback is refused with HTTP 400.
3. A valid callback only asks the host to check the order. The invoice becomes paid only when the plugin's status check
   (`verify_payment`, asked of PayU directly) reports the payment as `success` / `captured` with a readable amount.
4. If PayU cannot be reached, or its answer cannot be confirmed, the payment stays **pending**. It is never treated as
   paid. The host checks pending orders again later.

## Webhook (optional)

In the PayU dashboard you can set the payment webhook URL to
`https://<your panel>/api/plugins/payu/callback/webhook`. The webhook goes through the same hash check and has the same
effect as the return. It speeds up payments when the payer closes the browser before returning.

## Refunds

Full and partial refunds are sent with `cancel_refund_transaction`. Each refund gets a PayU token derived from the
host's refund id, so a retried refund cannot be paid out twice. PayU queues refunds, and the reference shown is PayU's
refund request id. A refund stays pending in Hostpanel until PayU reports it succeeded (`check_action_status_txnid`,
`var1` = the refund request id, see https://docs.payu.in/reference/check_action_status_api_with_request_id.md; PayU
documents two response shapes there, the nested `transaction_details` record and the flat `refund_status` answer, and
both are accepted) or failed. Only Indian rupee payments are accepted.

## Not supported

- Cancelling an open session: PayU's API can only void an *authorised* payment, not an unpaid checkout.
- Saved payment methods.
