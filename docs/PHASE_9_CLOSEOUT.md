# Phase 9 · Fixed commercial release plan

**HOLD.** All eleven [roadmap requirements](DEVELOPMENT_ROADMAP.md#phase-9--commercial-release) remain open at commercial scope. The [acceptance record](PHASE_9_ACCEPTANCE.md) documents private development and local rehearsals. The next decision is P9-C1. Physical devices are deferred by the owner. External transfers, paid AI, publication and managed scopes remain disabled.

Use these seven checkpoints in order. Roles below are proposed responsibilities pending named assignments. Each checkpoint requires dated evidence, the source revision, signed artifact digests, environment, accountable reviewer and outcome. Store sensitive records outside Git. Changes invalidate affected evidence and downstream decisions. Repeat affected checks within these checkpoints. Do not add further rehearsal slices as a condition of launch.

## P9-C1 · Freeze candidate and budgets

**Release owner.** Local regression and generated staging exist. A signed candidate, named operators and agreed production targets are missing. Approve the feature boundary, support contacts, incident and rollback owners, signing custody, supported OS versions and private test scope. Decide which simulated commerce features stay disabled. Live payment or settlement requires separate provider and commercial approval. Record approved workload mix, duration, concurrency, throughput, p95, device budgets, recovery time and permitted data loss. Produce traceable builds for both apps and the backend, a resolved software inventory and the candidate digest manifest. Exit with a clean local acceptance report, signed manifest and approved targets. No distribution is implied.

## P9-C2 · Accept both apps on hardware

**Mobile QA.** Emulator vault checks passed previously. Resume only after the owner authorizes hardware. Use the [device protocol](testing/release-devices.md) for Seller and Customer on physical iPhone and Android. Record callback delivery, secure storage, permission denial, interruption, restart, logout, installation and cleanup by build and OS. Include applicable camera and gallery flows. Exit with both device matrices signed and all blockers retested.

## P9-C3 · Qualify security and dependencies

**Independent reviewer.** Internal authority checks and cached package metadata are available. Obtain independently signed review results covering all nine controls, verify signer independence, and reconcile current transitive scans for NuGet, npm, pub, Android, iOS and images. Follow the [offline evidence contract](security/phase-9-assessment.md). Exit with both verifiers successful, no unknown components or unresolved findings, and documented remediation retests. No evidence may be sent externally under current restrictions.

## P9-C4 · Qualify private production infrastructure

**Operations owner.** Local Docker recovery, monitoring and synthetic reads passed. After separate authorization, validate restricted production deployment with real topology, scoped identity, migrations, durable commerce, off-host restore, independent key custody, failover, rollback and alert response. Reconcile mixed reads and writes and device timings against C1 targets. Include the earlier catalog probe limit in workload review. Exit with approved topology, signed production report, recovery drill and performance results within budget. Local throughput is historical context only.

## P9-C5 · Prepare stores and authorize private distribution

**Distribution owner.** Development metadata checks exist. Review [store preparation](deployment/store-preparation.md), production identifiers, signing, privacy disclosures, support and rollback instructions for both apps. Obtain explicit permission before any upload or invitation. Exit with accepted TestFlight installation evidence and reviewed App Store and Google Play packets. Public submission and publication remain separate decisions.

## P9-C6 · Run consented trials and retests

**Product owner.** Synthetic workflows exist. Obtain separate outreach and consent approval before recruiting. Follow the [beta protocol](testing/private-beta.md). Record Seller onboarding and Customer shopping outcomes, consent withdrawal handling, anonymized feedback, triage owners and regression retests. Stop for access or privacy incidents. Exit with both trial reports accepted and blockers resolved.

## P9-C7 · Decide and verify launch

**Release owner.** Reconcile every preceding record against the unchanged signed candidate. Require independent signoff, incident coverage, rollback thresholds and explicit owner authorization changing the publication and transfer restrictions before rollout. The current tools always return HOLD. A separately reviewed release change must reconcile actual evidence before allowing deployment. Verify rollout health, customer access and rollback readiness, record the owner closeout and only then mark Phase 9 complete. Paid AI and managed scopes remain disabled unless separately approved.
