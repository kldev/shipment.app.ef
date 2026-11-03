# 007. E-mails to customers

Status: rejected (2026-12-18) - the author decided not to build it. Only the templates exist (`libs/Shipment.Emails`,
`./verify emails`); no e-mail is sent. The text below stays as the record of the proposal.

## Goal

The customer learns by e-mail what happens to the order, above all when something was missing: what will be delivered,
what was not on the shelf and how much is refunded. It completes goal 2 of `PRODUCT.md`.

## Scope

- The context `notifications`: a log of the e-mails sent, one per event and recipient.
- Four e-mails, in HTML and plain text: order placed, packed in part, cancelled, delivered.
- The runner sends them over SMTP to the local MailPit (ADR 0007).
- The e-mail log on a page.

Out of scope: real recipients, e-mails to partners or couriers, text messages, languages other than English.

## Acceptance criteria

- [x] The templates render every line once, the total and the refund - `./verify emails` (`EmailTemplatesTests`)
- [ ] When an order is placed, the customer gets a confirmation with the lines, the fee, the tip and the total
- [ ] When an order is packed with missing lines, the customer gets what will come, what was missing and the refund
- [ ] When an order is cancelled, the customer gets the reason and the full refund
- [ ] When a shipment is delivered, the customer gets the delivered e-mail
- [ ] An event delivered twice sends one e-mail
- [ ] When SMTP does not answer, the e-mail is retried, and the other reactions to the event are not held up
- [ ] The log shows each e-mail with its event, recipient, time and result

## Surface

- Exists: `libs/Shipment.Emails` (`EmailSender`, `EmailTemplates`, the Liquid templates).
- New: slices in `Notifications/`, a schema `notifications` with its migration and grants, a handler in the runner, a
  page, a group `notifications` in `./verify`.

## Open questions

- Does an order packed in full get an e-mail, or only one with missing lines?
- Does a failed delivery get its own e-mail? There is no template for it.
