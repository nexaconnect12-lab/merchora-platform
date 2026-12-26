# Phase 9 release assessment

Decision **HOLD**. The Customer client now supports an opt-in HTTPS account profile alongside the generated debug realm. A real deployment and physical browser callback remain unverified. Seller mobile covers private setup. The Seller web catalog is private. Private commercial simulations now support [durable storage](modules/production-services.md). Live payment and settlement approval remains outstanding. No signed release candidate is identified.

Run `node scripts/release/assessment.mjs --report` to identify the checkout and print all eleven unresolved release requirements. Without --report the command exits 2. This is a hard stop under the current publication restriction. It never reads credentials or changes a deployment.

| Slice | Roadmap work | Required evidence before launch |
| --- | --- | --- |
| 1 | Assessment | Review scope, code revision and blockers |
| 2 | iPhone and Android | Device model, OS, build digest and both app results |
| 3 | TestFlight and stores | Approved identifiers, signing, disclosures and reviewed listings |
| 4 | Production deployment | Restricted staging, migration, restore, rollback, alerts |
| 5 | Security and performance | Release security review, agreed budgets and workload results |
| 6 | Seller beta and Customer feedback | Consent, observed trials, triage and retest |
| 7 | Launch | Independent evidence review and explicit owner decision |

Never treat a local rehearsal as physical, store, production or customer evidence. Keep external distribution, paid AI, managed scopes and publication off.

## Local evidence and launch review

Run `pwsh -File scripts/test-release-readiness.ps1` from the repository root with restored Flutter, Node and .NET dependencies. The runner verifies that the release decision still exits with HOLD. It does not install apps, sign builds, contact beta participants or deploy. Native checks are separate.

| Check | Result |
| --- | --- |
| Mobile | Both analyzers clean. Seller 49 passed, one opt-in development TLS check skipped. Customer 10 passed. |
| Android emulator | Both native vault tests passed. Temporary packages and debug forwards removed. Physical devices deferred by owner. |
| Platform | 700 passed, 513 skipped. No pending model changes. |
| Seller web | Type checking and 124 tests passed. |
| Release tools | Six checks passed. Development identities and metadata matched. |
| Local catalog | 20 successful measured reads, median 4.47 ms, p95 5.89 ms. A 40-read attempt failed during repeated requests. The shorter probe fits the shared fixture budget. No rate limit was changed. |
| Recovery | SQLite snapshot restored readiness and preserved store identifiers. |

See [devices](testing/release-devices.md), [distribution packets](deployment/store-preparation.md), [recovery](deployment/recovery-drill.md), [probe](testing/release-probe.md) and [beta](testing/private-beta.md).

Phase 9 remains open. No physical iPhone or Android acceptance, TestFlight distribution, store submission, live deployment, independent security assessment, production load certification, real beta, feedback or commercial launch occurred. The local tests provide no approval to send data or enroll people.

Next validate the new account profile against an authorized staging identity provider, rehearse the journal migration and restore on a staging clone and review operational controls. For each eventual candidate bind the evidence to commit and signed artifact digest. Record operators, review decisions, test dates, open incidents, monitoring thresholds and a rehearsed rollback owner. Stop for any missing evidence, unresolved critical finding or revoked consent. Require an explicit change to the publication restriction and independent launch signoff before any rollout.
