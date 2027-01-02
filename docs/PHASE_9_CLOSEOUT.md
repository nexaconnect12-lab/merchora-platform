# Phase 9 · Fixed commercial release plan

**HOLD.** All eleven [roadmap requirements](DEVELOPMENT_ROADMAP.md#phase-9--commercial-release) remain open at commercial scope. The [acceptance record](PHASE_9_ACCEPTANCE.md) documents private development and local rehearsals. P9-C1 has an approved private scope, approved targets and a frozen source snapshot. Roles and signing remain pending. Physical devices are deferred by the owner. External transfers, paid AI, publication and managed scopes remain disabled.

Use these seven checkpoints in order. Roles below are proposed responsibilities pending named assignments. Each checkpoint requires dated evidence, the source revision, signed artifact digests, environment, accountable reviewer and outcome. Store sensitive records outside Git. Changes invalidate affected evidence and downstream decisions. Repeat affected checks within these checkpoints. Do not add further rehearsal slices as a condition of launch.

## P9-C1 · Freeze candidate and budgets

**Owner-approved private scope.** Seller and Customer use generated data and simulated commerce only. Live payments, settlement, external integrations, data transfers, paid AI, managed scopes and publication remain disabled. No device installation, distribution or launch is authorized.

**Source freeze.** The accepted source is `554d08f660f87fc21378e7b08fadaeeb41ad2ea2`, tree `67467d725eadfda28a0de2f40c711704634b92f9`. The later checkpoint tooling commit is separate. The local archive, acceptance results, dependency inventory, infrastructure observations, health evidence, security packet, objectives and unsigned SHA-256 manifest are in `.artifacts/freeze/<revision>/`. No binaries or credentials are accepted as signed builds. The snapshot records existing advisory and infrastructure gaps.

Run `node scripts/release/freeze.mjs --verify <trusted-manifest-sha256>` with the separately recorded digest to compare the archived source to Git and verify all frozen inputs. The initial `--create` operation requires the original local evidence, writes a new directory and refuses replacement. Retain the original evidence. A changed candidate requires renewed acceptance and a separate snapshot. The digest provides an integrity check and carries no signing authority.

**Approved qualification targets.** Use [objectives.json](../scripts/release/objectives.json) as the exact future qualification policy. These are acceptance thresholds. No production or device pass is claimed.

| Measure | Acceptance |
| --- | --- |
| Mixed traffic | At least 1,800 seconds, 64 concurrent users and 50 requests per second |
| Workload | 80% reads and 20% writes, at least 72,000 reads and 18,000 writes at the minimum duration and rate |
| Reliability | Zero errors and p95 at most 500 ms |
| Recovery | Restore within 1,800 seconds and data loss at most 300 seconds |
| Physical devices | Both apps on iOS 16+ and Android 10+, cold start at most 3,000 ms and screen response at most 1,000 ms |

**Open exit conditions.** The owner deferred named release, support, incident, rollback and signing custody assignments. Record them privately. Obtain traceable signed Seller, Customer and backend builds, resolved candidate software inventory and a signed digest manifest bound to the tested revision. Reconcile those artifacts and assignments before declaring P9-C1 complete. Physical testing remains deferred.

## P9-C2 · Accept both apps on hardware

**Mobile QA.** The offline P9-C2 worksheet generator and structural checks are prepared for all four native pairings. Physical execution remains deferred and P9-C1 remains open. Emulator vault checks passed previously. Resume only after the owner authorizes hardware. Use the [device protocol](testing/release-devices.md) for Seller and Customer on physical iPhone and Android. Record callback delivery, secure storage, permission denial, interruption, restart, logout, installation and cleanup by build and OS. Include applicable camera and gallery flows. Exit with both device matrices signed and all blockers retested.

## P9-C3 · Qualify security and dependencies

**Independent reviewer.** Local P9-C3 preparation now reconciles the frozen evidence against current local dependency inputs. Independent signoff and all six signed scan groups remain pending. Internal authority checks and cached package metadata are available. Obtain independently signed review results covering all nine controls, verify signer independence, and reconcile current transitive scans for NuGet, npm, pub, Android, iOS and images. Follow the [offline evidence contract](security/phase-9-assessment.md). Exit with both verifiers successful, no unknown components or unresolved findings, and documented remediation retests. No evidence may be sent externally under current restrictions.

## P9-C4 · Qualify private production infrastructure

**Operations owner.** The [offline qualification packet and runbook](deployment/phase-9-infrastructure.md) are prepared. All nine production checks remain pending. Local Docker recovery, monitoring and synthetic reads passed. After separate authorization, validate restricted production deployment with real topology, scoped identity, migrations, durable commerce, off-host restore, independent key custody, failover, rollback and alert response. Reconcile mixed reads and writes and device timings against C1 targets. Include the earlier catalog probe limit in workload review. Exit with approved topology, signed production report, recovery drill and performance results within budget. Local throughput is historical context only.

## P9-C5 · Prepare stores and authorize private distribution

**Distribution owner.** Six frozen-source draft packets and local worksheet checks are prepared. Signing, branding, physical acceptance, disclosures and distribution authorization remain pending. Review [store preparation](deployment/store-preparation.md), production identifiers, signing, privacy disclosures, support and rollback instructions for both apps. Obtain explicit permission before any upload or invitation. Exit with accepted TestFlight installation evidence and reviewed App Store and Google Play packets. Public submission and publication remain separate decisions.

## P9-C6 · Run consented trials and retests

**Product owner.** Frozen-source moderator guides and synthetic consent, withdrawal and triage rehearsals are prepared. Customer shopping remains debug-only. Actual cohort activity and both reports are pending. Obtain separate outreach and consent approval before recruiting. Follow the [beta protocol](testing/private-beta.md). Record Seller onboarding and Customer shopping outcomes, consent withdrawal handling, anonymized feedback, triage owners and regression retests. Stop for access or privacy incidents. Exit with both trial reports accepted and blockers resolved.

## P9-C7 · Decide and verify launch

**Release owner.** Offline decision preparation is complete. All eleven commercial requirements remain open. Reconcile every preceding record against the unchanged signed candidate. Require independent signoff, incident coverage, rollback thresholds and explicit owner authorization changing the publication and transfer restrictions before rollout. The current tools always return HOLD. A separately reviewed release change must reconcile actual evidence before allowing deployment. Verify rollout health, customer access and rollback readiness, record the owner closeout and only then mark Phase 9 complete. Paid AI and managed scopes remain disabled unless separately approved.

### Final gap review

| Checkpoint | Local evidence available | Action before owner closeout |
| --- | --- | --- |
| C1 | Tested source 554d08f, approved private scope, budgets and unsigned manifest | Assign release, support, incident, rollback and signing owners. Bind signed Seller, Customer and backend builds and resolved inventories to the candidate. |
| C2 | Four deferred app and platform worksheets | Authorize devices and collect signed results for both apps on physical iPhone and Android. |
| C3 | Nine controls, six internal observations, 797 package entries across three ecosystems | Assess independently, resolve findings and obtain six current advisory reports including native and image inventories. |
| C4 | Local staging, recovery and 48 smoke requests in the freeze | Qualify all nine checks on approved infrastructure. Measure at least 90,000 mixed requests at C1 targets plus physical timings. |
| C5 | Six local draft packets | Review shared icons, disclosures, permissions, support and artifacts. Obtain separate distribution authority and installation evidence. |
| C6 | Two synthetic rehearsal guides | Qualify Customer shopping beyond debug fixtures before trials. Obtain consent and accepted Seller and Customer reports with blocker retests. |
| C7 | Local HOLD report and decision worksheet | Independently reconcile candidate evidence and secure explicit permission changes, a dated decision and rollout verification. |

A changed Customer build, branding or configuration requires renewed acceptance of affected evidence. No release date is inferred. The first unresolved dependency is C1 ownership and signing. The owner has deferred these and device access.

### Reproduce the decision packet

From a clean trusted Windows checkout, use the separately retained P9-C1 digest with `node scripts/release/launch.mjs <trusted-manifest-sha256> --report`. Keep the original Git objects, local freeze, restored dependency assets, NuGet cache and preparation files available. This runs a local cache check and recomputes the C2 through C6 preparation files in memory. It compares them to the saved worksheets and packets. It does not rerun the historical acceptance suite, read private participant records, contact stores or change any authorization.

Review `decision.md` and `readiness.json` in `.artifacts/launch/<frozen-revision>/`. The JSON binds the source, tooling revision, packet hashes and decision worksheet digest. Report mode exits zero for successful reconciliation. Omitting `--report` returns 2 for HOLD. Missing or changed records are errors. Disregard earlier outputs if a run fails. Investigate mismatches before regenerating any packet, especially changed dependency inputs or cache metadata.

This report describes the frozen preparation boundary only. It cannot ingest an approval or promote a candidate. Future signed records require separate verification and a reviewed release change. Do not treat a checked box as evidence.

### Decision meeting and rollback record

Record the proposed window, explicit scope, candidate digest, evidence references and validity, incident status, reviewer independence, dissent, unresolved risks and dated owner disposition in approved private storage. Leave the decision pending while permission or evidence is absent. No upload, activation, enrollment, payment, publication or external transfer is authorized here.

For a separately authorized future rollout, name the on-call and rollback owners, previous compatible build, data reconciliation method and observation window. Stop on private exposure, incorrect identity, payment or order inconsistency, missing monitoring, revoked permission or a breached approved budget. Contain affected traffic, preserve sanitized evidence, invoke the approved rollback procedure and reconcile acknowledged writes before requesting a new decision. Require post-rollout health, access and owner closeout records.
