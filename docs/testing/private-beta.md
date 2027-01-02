# Phase 9 · P9-C6 private beta preparation

**Human trials are deferred.** The local rehearsal uses generated choices only. No outreach, recruitment, recording, analytics, uploads, live purchases, paid AI or publication are authorized.

Run `node scripts/release/beta-preparation.mjs <trusted-manifest-sha256>` with the separately retained [P9-C1 freeze digest](../PHASE_9_CLOSEOUT.md). The generator verifies the local archive and evidence, reads source files at revision `554d08f660f87fc21378e7b08fadaeeb41ad2ea2` and checks the moderator sequence in memory. It refreshes only `.artifacts/beta/<revision>/preparation.json`. This file contains prompts, source hashes, scope limits and pending approvals. It contains no trial results. A failed check invalidates earlier output for the run.

## Moderator guide

| Journey | Task after consent and sign-in | Debrief |
| --- | --- | --- |
| Seller | Complete setup and reopen a changed private store setting on mobile. Switch to Seller web using the same generated store, save a product draft, reopen it and compare confirmed facts. Sign out of both surfaces. | Record the first step requiring help separately from the Seller's chosen answer. |
| Customer | Use the debug fixture to compare stock, price and cart totals. Place one simulated order and locate its status. Sign out. | Ask which step was unclear. Offer steps, none or prefer not to answer. |

The Seller draft task requires the web app. The Customer shopping path is debug-only. A human shopping trial requires a supported candidate and renewed review of that flow. Neither a debug walkthrough nor an in-memory rehearsal counts as customer acceptance.

## Before any future human session

Require the preceding checkpoints, separate outreach approval, an approved cohort, a facilitator, support and incident contacts, a signed build, a retention period, a deletion procedure and a withdrawal contact. Confirm the participant understands the scope before sign-in. Do not send invitations or collect consent through these scripts.

Proposed explanation for later review:

> Participation is voluntary. You will use a test account and generated products. No money will change hands. We plan to count task outcomes, where assistance was needed and issue categories. You can skip feedback or stop at any time. Before you decide, we will explain who can see these counts, how long they are kept and how to request deletion.

If consent is declined, missing or withdrawn, stop. End private sessions, clear observations and follow the approved deletion procedure for any previously retained data. The helper clears only its own in-memory state. It cannot revoke real sessions or erase records held elsewhere. Never include names, credentials, personal media, device identifiers, order references or raw comments in a rehearsal.

## Triage and exit

- Classify issues as access, privacy, accuracy, usability or reliability. Stop for access, privacy or any blocker. Preserve the stop even if a participant finishes the last task. Use the approved incident process separately.
- Assign remaining issues to the responsible app team. Reproduce major issues with generated data and retest before another cohort. Track the source and corrected build digests, task, severity, assigned role, clean-session retest and outcome privately.
- Prepare separate Seller and Customer reports only after authorized trials. Include approved scope, consent and withdrawal handling, aggregated completion and assistance counts, optional responses, unresolved findings and evidence of retests. Exclude withdrawn contributions. Review small groups for identification risk.
- Require the product owner's acceptance of both reports and resolution of all blockers. The rehearsal never advances a launch decision.

Run `node --test scripts/release/beta*.test.mjs` for deterministic local checks.
