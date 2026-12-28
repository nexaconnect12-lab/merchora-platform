# Production readiness · Phases 1–17

**HOLD.** Private acceptance covers individual applications and isolated integrations. It grants no signing, transfer, managed-scope activation, paid AI, real payment or publication authority. No replacement launch process is created. Follow the [seven existing checkpoints](PHASE_9_CLOSEOUT.md) in order.

## First decision at P9-C1

The release owner must select the candidate boundary and assign named release, support, incident, signing and rollback owners. Recommendation for the first qualification candidate is Seller web private drafting, local editing and reviewed manual packages. Exclude public listing, connected buyer checkout, live providers and optional standalone tools until separately qualified. Alternatively include the connected marketplace only after addressing the [integration dependencies](PLATFORM_INTEGRATION_GAPS.md). Record included clients and exclusions explicitly. The narrower proposal does not waive any commercial gate.

The original Phase 9 freeze predates Phases 10–17. Retain that archive unchanged. Identify a clean revision after candidate selection, record exact configuration and dependency inputs, rerun affected acceptance, resolve skipped tests relevant to the selected features and obtain signed artifacts and manifest. A local source digest alone is insufficient. Invalidate affected evidence after any change.

## Remaining execution order

| Checkpoint | Accountable role pending assignment | Required result |
| --- | --- | --- |
| P9-C1 | Release owner | Approved scope and budgets, role roster, signed candidate and rollback build. |
| P9-C2 | Mobile QA | Resume deferred iPhone and Android testing only with owner authorization. Verify both apps, login redirects, key storage, permissions, interruptions, restarts and logout. Attach signed device reports. |
| P9-C3 | Independent reviewer | Review all nine controls. Verify signed current NuGet, npm, pub, Android, iOS and image scans. Resolve unknowns and retest findings. |
| P9-C4 | Operations owner | Qualify production topology, access controls, migrations, replay, load, alert response and rollback. Demonstrate off-host recovery under independent key custody and reconcile orders, stock and media after restore. Local replicas and test keys do not qualify. |
| P9-C5 | Distribution owner | Approve identifiers, disclosures, support and signed store packets. Obtain separate authorization before any upload, invitation or TestFlight installation. |
| P9-C6 | Product owner | Approve participants and consent, observe Seller onboarding and Customer tasks, triage and retest blockers. Keep participant data outside Git. |
| P9-C7 | Release owner | Reconcile candidate-bound evidence and outstanding risks. Require explicit owner decision and separate publication permission. Missing or stale evidence keeps HOLD. |

## Budgets and stop conditions

Use [approved objectives](../scripts/release/objectives.json). For 30 minutes sustain 64 concurrent users and at least 50 requests/second with 80% reads and 20% writes, p95 ≤500 ms and zero errors. Restore within 30 minutes with ≤5 minutes of data loss. On iOS 16+ and Android 10+ require cold start ≤3 seconds and screen response ≤1 second. These are targets, not current measurements.

Stop qualification on authority leakage, duplicate financial effects, unbalanced inventory, failed restoration or exceeded budgets. Preserve evidence, isolate writes, notify the assigned incident owner and exercise the approved rollback on the qualification environment. Reconcile against the last verified journal before resuming. Do not drop populated history. Require a new review of affected checkpoints after remediation.

## Evidence handoff

For each checkpoint retain the revision, artifact digests, test environment, dated results, explicit exclusions, responsible reviewer and evidence locations. Keep credentials and private evidence outside the repository. Run `node scripts/platform/inventory.mjs` to list the current source, historical record hashes, seven checkpoint assignments and eleven pending commercial requirements. Review the decision packet using the separately trusted original digest only for its own frozen revision.
