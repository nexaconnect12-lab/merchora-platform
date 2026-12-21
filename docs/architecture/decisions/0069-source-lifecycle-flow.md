# ADR 0069 — Consolidated disposable reviewer lifecycle validation

Accepted for Admin S4 on 2026-12-21. Follows [ADR 0068](0068-source-step-consumption.md). Seller Phase 1 P1-C3 remains a separate owner closeout.

## Decision

Seed a single identity-bound enrollment before retiring unrelated database roles. After staging, build each wire command from guarded transition and confirmation reads. Carry the same enrollment through MFA validation, independent review by a second operator and activation by the proposer. Each action requires fresh issued operator and candidate sessions, explicit consent, a one-shot claim, generated MFA callback, encrypted root and step, and transactional consumption.

Discard the command result to simulate response loss. Revoke the original sessions, reject the retired session and command retry, then recover the original receipt through an authorized fresh session for the same actor. Reject the other actor. Check all three receipts again after activation, including the original events and revisions.

In four separate cases withdraw a participant after the next proof is ready and before consumption. Exercise the candidate and proposer before review and the candidate and independent reviewer before activation. Deny the next transition and access to the prior receipt. Preserve committed state, audit, receipts and consumption counts without consuming the prepared proof.

## Limits

Run `node scripts/test-review-persistence.mjs --source-lifecycle-flow`. The fixture uses generated identities and trusted callback facts. This validates the private adapters with PostgreSQL. No external identity provider, HTTP transport, browser, shared reviewer, managed scope or runtime service is activated.
