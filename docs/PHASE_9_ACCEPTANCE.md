# Phase 9 release assessment

Decision **HOLD**. The Customer client now supports an opt-in HTTPS account profile alongside the generated debug realm. Genuine Keycloak browser authorization passed on isolated local Docker staging. Native callback delivery on physical devices remains unverified. Seller mobile covers private setup. The Seller web catalog is private. Private commercial simulations now support [durable storage](modules/production-services.md). Live payment and settlement approval remains outstanding. No signed release candidate is identified.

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

## P9-C7 launch decision preparation

**HOLD.** All seven preparation checkpoints have local materials. All eleven commercial gates remain open. Start with deferred C1 assignments and signed build custody. The [final gap review and decision procedure](PHASE_9_CLOSEOUT.md#final-gap-review) separates local evidence from outstanding approvals. The source snapshot remains 554d08f. Later tooling revisions do not change that candidate.

## Consolidated acceptance and gaps

Follow the [fixed seven-checkpoint plan](PHASE_9_CLOSEOUT.md). P9-C1 has frozen the accepted source and local evidence. The owner approved private scope and qualification targets while deferring role assignments and signing. All eleven commercial gates remain pending. Owner closeout is P9-C7.

Run `pwsh -NoProfile -File scripts/test-phase9.ps1` in a clean Windows checkout with restored dependencies and local Docker Desktop images. This runs the mobile, web and platform regressions, release checks, migration comparison, internal security assessment, disposable staging and recovery plus all three evidence verifiers. A successful exit means local checks completed and evidence status was reconciled. Missing external records remain pending. Errors, changed revisions or inconsistent results fail the run. Inspect the current revision and timestamps in `.artifacts/security/phase9.json`. Keep the report private.

The consolidated run uses the short staging workload. Device, capacity and sustained traffic records below are historical and must be repeated for the intended release candidate. Skipped tests are outside the passing total.

## Earlier local evidence and launch review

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

[Local staging](modules/private-staging.md) passed HTTPS gateway checks, genuine generated Customer and Seller Keycloak sign-in, Customer session logout and refresh denial, cross-purpose denial, an API restart and independent PostgreSQL and private PNG recovery. Thirteen source events remained unchanged after the restored service recorded a fourteenth event. The test used generated subjects and private simulations. It did not activate public services or retain a running deployment.

[Private staging operations](modules/operations.md) added runtime hardening, three encrypted local recovery points, Keycloak replacement, independent cold restores, monitoring and a bounded mixed HTTPS workload. Both generated roles signed in again with their original access. This is local evidence only.

The portable encrypted replica recovered locally. The Windows daily verification task restored three generations on demand. The sign-in monitor observed the planned provider outage and recovery. Extended private HTTPS validation passed 192 requests across three stages. Off-host custody, unattended service monitoring and production performance qualification remain open.

Next review independent backup custody, production identity recovery and representative sustained load. For each eventual candidate bind the evidence to commit and signed artifact digest. Record operators, review decisions, test dates, open incidents, monitoring thresholds and a rehearsed rollback owner. Stop for any missing evidence, unresolved critical finding or revoked consent. Require an explicit change to the publication restriction and independent launch signoff before any rollout.

[Security assessment preparation](security/phase-9-assessment.md) provides a local source inventory and review record template. The test custodian operated under the same Windows account. The sustained staging test used 1,200 paced requests and synthetic identities. Independent custody enrollment, release assessment and production capacity qualification remain open.

Internal operations assessment passed on 85e9a39 with 29 authority checks and isolated recovery. The [operations notes](modules/operations.md) record offline dependency coverage and local 64-Customer capacity results. The release security and performance requirements remain open until independent candidate assessment, current cross-ecosystem advisory coverage and representative production infrastructure, workload mix and owner-approved service objectives are available.
