# Private staging operations

Run `pwsh -File scripts/test-staging.ps1` from the root of a trusted checkout on Windows with the [staging prerequisites](private-staging.md). The runner builds, deploys, exercises and tears down an isolated deployment. It runs one drill per invocation. It does not install a scheduler or leave a service listening. Use a single runner per checkout. All identities, commerce activity and media are synthetic.

## Encrypted retention and recovery

The owner selected three verified local recovery points. Each run stops its original Keycloak instance, captures the dedicated realm database, platform database and one bound private original, then writes an authenticated encrypted file under `.artifacts/operations/backups`. Each generation has a fresh AES-256-GCM key and nonce. Windows current-user DPAPI protects the key. Keep this directory out of source control. Treat encrypted archives as sensitive because they include generated provider credentials and signing material.

The runner flushes the pending file and reads it back before restoring. Promotion follows the fresh identity login, database, private object and source-isolation checks. Only matching, authenticated generations beyond the newest three are rotated. If a run fails, inspect the status and retained files. For an interrupted lock, confirm no staging process remains before removing only the orphaned .retention.lock. Do not delete prior verified files to fix a key error.

- Run `node scripts/staging/vault.mjs` to authenticate retained files without exporting plaintext.
- Run `node scripts/staging/cold-restore.mjs` for the newest backup or append a listed .mcb filename to select an earlier one. Only files in the local retention directory are eligible. The command restores both databases into empty, private containers. It checks the ledger, unpublished store, media digest, generated users and mobile clients, then removes the temporary resources.
- The full staging drill additionally exercises restored API authorization, actual Keycloak login, scoped media retrieval and an independent write. It does not certify session revocation across a production disaster. Reconcile credentials, active sessions, signing keys and revocation history before any real recovery.
- Loss of this Windows profile or the local disk can make every generation inaccessible. This policy does not provide geographic redundancy, portable key custody, immutable offsite retention or a production recovery objective.

## Monitoring and bounded traffic

The current run writes `.artifacts/operations/health.json` with UTC samples, durations, status codes, service state and aggregate load results. A local console transition records liveness failure, dependency unavailability, guest-gateway failure, unexpected anonymous access or recovery. The monitor operates during the staging drill. Synchronous Docker operations may delay sampling. Check the runner exit code for teardown and cold recovery outcomes as well as the health report.

During a provider interruption expect live 200, ready 503 and guest account 401. If guest access succeeds, stop testing, keep traffic isolated and investigate authorization. On dependency failure keep traffic drained until readiness, identity and ownership checks pass. No external notifications are dispatched.

Four workers perform 48 requests after identity recovery. They check 24 Customer self reads, 12 Seller billing reads and 12 expected Customer denials on Seller billing. The gate requires zero mismatches, nearest-rank p95 at most 2 seconds and maximum at most 5 seconds. These are provisional local smoke limits. Establish separate sustained load, alerting and service objectives before launch.

## Phase 9 · Operations slice 1 — Docker runtime hardening

Read-only API and gateway containers run as app without Linux capabilities, with bounded temporary storage, diagnostics disabled and no privilege escalation. Process limits, private ingress headers and restart provisioning passed the full staging drill. Encrypted retention follows.

## Phase 9 · Operations slice 2 — Encrypted local recovery points

The Windows staging runner encrypts the PostgreSQL archive and private original with AES-256-GCM. DPAPI protects each file key under the current user. The newest three verified generations are retained outside Git. Rotation, failed recovery and tampering tests passed. Identity disaster recovery follows.

## Phase 9 · Operations slice 3 — Identity-provider disaster recovery

The generated Keycloak realms use a dedicated PostgreSQL service. During the drill the original provider stops and an encrypted dump restores into a new database. A replacement provider starts without realm import. Fresh browser sessions match the original Customer subject and Seller billing projection. Monitoring follows.

## Phase 9 · Operations slice 4 — Private staging monitoring

The local monitor records status codes, timing and transitions without response bodies. During a controlled identity outage, liveness returned 200, readiness returned 503 and anonymous access remained 401. The system recovered to healthy. Bounded load validation follows.

## Phase 9 · Operations slice 5 — Bounded HTTPS load acceptance

Four workers verified 48 mixed Customer account, Seller billing and expected cross-purpose denials with zero errors. Local p50 was 9 ms and p95 was 14 ms. These measurements cover a local smoke test only. Independent cold recovery follows.

## Phase 9 · Operations slice 6 — Independent cold recovery and operational acceptance

Three retained generations passed cold restores in isolated containers. The final staging runner again passed all three operations tests, fresh identity sign-in, media integrity, 48 traffic checks with zero errors, cleanup, reopening all three backups and a cold restore of the newest. Local p50 was 8 ms and p95 was 14 ms. Release remains on hold. Next review offsite custody and sustained-load objectives.

## Phase 9 · Operations slice 7 — Portable recovery architecture

Run `node scripts/staging/replica.mjs` to decrypt the newest staging generation under the current Windows user and seal platform, provider and media together using AES-256-GCM and an ephemeral RSA-3072 OAEP-SHA256 recipient. The sender holds the generation and digest separately. Local disk readback and fresh PostgreSQL recovery passed, including negative tests for substitution, tampering and wrong recipient. The drill removes its package. External transfer stays disabled. Real offsite protection still requires an approved independent destination, pinned recipient, separately protected receipt ledger and key custody, immutable retention and a second-host restore.

## Phase 9 · Operations slice 8 — Daily recovery verification

Installed the limited interactive Windows task at 09:00 local with missed-start catch-up. Its on-demand scheduler run passed all three cold restores under the retention lock. Use `./scripts/staging-task.ps1 Install`, `Status` or `Remove` in a trusted checkout. Requires the signed-in owner, Docker Desktop, Node and pwsh. Inspect `.artifacts/operations/recovery-status.json` and LastTaskResult. After forced termination check for live writers and owned Docker resources before manually clearing a stale retention lock. This verifies existing backups and does not create daily snapshots.

## Phase 9 · Operations slice 9 — Continuous local monitoring

Installed and started the current-user sign-in task. Five tests passed and the independent process recorded idle with no alerts. Use `./scripts/staging-task.ps1 Install -Monitor`, `Status -Monitor` or `Remove -Monitor`. Inspect `.artifacts/operations/watch.json` for the latest 120 samples this session. Check heartbeat age before trusting it. Polling runs every 15 seconds idle and five seconds during announced staging, with pinned local TLS probes and alerts for guest access, backup age over 48 hours and recovery overdue after 26 hours. After a crash check the recorded process and owned resources before clearing orphaned active.json. Alerts stay local.

## Phase 9 · Operations slice 10 — Extended staging performance validation

Run `pwsh -File scripts/test-staging.ps1 -Extended` for 36 paced batches spaced at least two seconds apart, with concurrency 4, 8 and 4. Each batch checks Customer access, exact Seller billing, cross-purpose denial and health. Every phase and the aggregate require exact counts, zero errors, p95 within 2 seconds and maximum within 5 seconds. All 192 requests passed locally with p50 12 ms, p95 24 ms and maximum 34 ms. The independent monitor observed unready then healthy. Restore, private media, identity and cleanup checks passed. This bounded drill leaves production capacity and release on hold.

## Phase 9 · Operations slice 11 — Isolated recovery-key custody rehearsal

Run `node scripts/staging/custody.mjs` after local staging. A disposable custodian process returns only a public key, stores encrypted PKCS#8 locally and exits. A new process receives a random unlock secret via stdin, checks the recipient fingerprint and receipt, then restores the encrypted package. Wrong-secret denial and full recovery passed. The harness removes its test directory. This models separate roles under one Windows account. The harness controls the secret and receipt. Actual enrollment, separate access controls, independent fingerprint confirmation and operator-held recovery material remain pending. Never supply live material or import untrusted archives.

## Phase 9 · Operations slice 12 — Sustained private HTTPS workload

Run `pwsh -File scripts/test-staging.ps1 -Sustained` on local staging. Ten 30-second windows with eight concurrent requests per batch passed 1,200 requests in 302.592 seconds. Each window checked 15 Customer reads, 15 Seller billing reads, 15 expected denials and 75 health probes. Fresh browser logins separate two rounds. Zero errors, window p95 22–28 ms and maximum 53 ms. Per-window and round latency checks, logout, restore and cleanup passed. This paced local workload leaves production capacity and device performance open.

## Phase 9 · Operations slice 13 — Independent security assessment preparation

Run `node scripts/release/security.mjs` from a clean checkout for a local revision-bound inventory of dependency inputs and evidence references. The assessment guide in docs/security/phase-9-assessment.md defines review boundaries, evidence handling, findings and retests. Eight release tests passed. All nine controls await review and all eleven release gates remain pending. No evidence transfer, publication or paid AI.

## Phase 9 · Operations slice 14 — Internal security control assessment

Run `./scripts/test-security-assessment.ps1` on a clean checkout. The internal assessment binds the review packet to HEAD, requires both .NET authority suites, release tests, fresh isolated staging and a restarted custody drill. Inspect `.artifacts/security/internal.json` for completion, scope and health evidence digest. Only a completed run for the intended revision counts. This assessment grants no independent approval. Privacy, devices, dependencies and signed candidate review stay open.

## Phase 9 · Operations slice 15 — Offline dependency audit

Run `./scripts/audit-dependencies.ps1` on Windows with resolved local assets and the NuGet.org advisory cache. Missing evidence stops the run and findings exit 2. Inspect `.artifacts/security/dependencies.json` for input hashes, cache times and findings. Two stale test graphs were refreshed from installed packages. The rerun checked 234 resolved .NET entries with 99 distinct package versions and zero cached matches. Registry and integrity metadata checks passed for 432 npm and 131 hosted pub entries. Cache freshness, npm and pub advisory coverage, installed byte verification and container image assessment remain open.

## Phase 9 · Operations slice 16 — Authenticated capacity test on local staging

Use `./scripts/test-staging.ps1 -Scale` with cached staging prerequisites. Four concurrent browser launches at a time establish 64 distinct generated Customer sessions. At 1.25-second intervals the test checks exact subjects, issuer and private caching with a Seller billing read every second batch. Across 16, 64 and 16 Customer stages all 5,820 reads passed. Stage p95 was 57, 84 and 24 ms. Peak sustained throughput was 51 requests per second for 100.5 seconds. Session logout, refresh denial and recovery passed. This single-host synthetic read profile excludes production topology, representative write mix and device latency. Launch remains on HOLD.

## Phase 9 · Operations slice 17 — Independent review evidence validation

Run `node scripts/release/evidence.mjs` on a clean checkout. Missing independent evidence exits 2. The verifier regenerates the nine-control packet and checks the detached Ed25519 signature, independently supplied signer pin, candidate, validity window, exact control set and report hash. Self-assessment cannot fill the missing reviewer role. The owner confirmed no independent results are available. Launch stays on hold.

## Phase 9 · Operations slice 18 — Advisory coverage reconciliation

Run `node scripts/release/coverage.mjs` for local inventory refresh and six-family signed scan reconciliation. Exact paths and versions are available for 234 .NET, 432 npm and 131 hosted pub entries. Unknown, stale, missing, mismatched or unresolved results block completion. Native Android, iOS and image coverage depends on candidate-bound scanner attestations. No complete current signed advisory bundle was available. Cached NuGet results alone cannot meet the coverage gate.

## Phase 9 · Operations slice 19 — Infrastructure qualification evidence

The offline infrastructure verifier inventories six local Docker Desktop images, binds the staging recovery result to the source revision and checks separately signed production evidence against topology, rollback, availability and approved performance objectives. See docs/security/phase-9-assessment.md for the input contract and operator checks. No production deployment, independent approval or complete advisory evidence was available. All three gates remain open.

## Phase 9 · Operations slice 20 — Fixed commercial closeout sequence

The seven checkpoints in docs/PHASE_9_CLOSEOUT.md assign all eleven commercial requirements exactly once. Thirteen release tests passed, including missing and duplicate requirement checks. P9-C1 requires a signed candidate, named owners and agreed budgets. Device testing remains deferred. Independent, production, distribution, trial and launch approvals remain pending.

## Phase 9 · Operations slice 21 — Consolidated Phase 9 local acceptance

Use `pwsh -NoProfile -File scripts/test-phase9.ps1` for the clean-revision acceptance run and inspect `.artifacts/security/phase9.json`. See docs/PHASE_9_ACCEPTANCE.md and docs/PHASE_9_CLOSEOUT.md for historical gaps and the fixed P9-C1 through P9-C7 exit criteria. The local report keeps commercial launch on HOLD. No owner closeout or publication approval has been granted.

## Phase 9 · P9-C1 — Private source freeze and approved targets

The owner approved private synthetic Seller and Customer testing and the P9-C1 budgets in scripts/release/objectives.json. Accepted revision 554d08f and its local evidence are frozen separately from the checkpoint tooling. See docs/PHASE_9_CLOSEOUT.md for verification, target definitions and outstanding assignments. Roles, signed builds and the signed candidate manifest remain pending. Commercial launch stays on HOLD.

## Phase 9 · P9-C2 — Physical device acceptance preparation

The offline packet covers Seller and Customer on iOS 16+ and Android 10+. Run `node scripts/release/devices.mjs` to generate four deferred worksheets. See docs/testing/release-devices.md for evidence fields, approved timing limits, cleanup and validation. No devices were used. P9-C1 signing and roles remain pending, P9-C2 hardware execution is deferred and launch stays on HOLD.

## Phase 9 · P9-C3 — Frozen independent review and dependency preparation

The local qualification packet reconciles the nine-control frozen review scope and 797 component entries. Internal evidence covers six controls. Independent review, signed candidate binding and six current advisory reports remain pending. See docs/security/phase-9-assessment.md. No external data transfers, paid AI, managed scopes or publication are enabled.

## Phase 9 · P9-C4 — Local production infrastructure qualification preparation

The frozen staging evidence was verified against P9-C1. The local preparation packet covers eight topology layers, nine pending production checks and 90,000 minimum mixed requests. See docs/deployment/phase-9-infrastructure.md for the offline command, worksheet and stop conditions. No production resources were contacted or qualified. Commercial launch stays on HOLD.

## Phase 9 · P9-C5 — TestFlight and store preparation

Six frozen-source packets cover Seller and Customer across TestFlight, App Store and Google Play. See docs/deployment/store-preparation.md for local regeneration and review. Shared source icons need branding review. Signed artifacts, device acceptance, disclosures and distribution authorization remain pending. No upload, invitation or publication occurred.

## Phase 9 · P9-C6 — Seller beta and Customer feedback preparation

The private local packet covers Seller setup on mobile, draft review on Seller web and debug-only Customer shopping. Both synthetic journeys exercise consent, withdrawal, incident stops and retest routing. See docs/testing/private-beta.md. No participants were contacted and no trial observations were retained. Human acceptance and launch remain pending.

## Phase 9 · P9-C7 — Launch readiness and decision preparation

The local assessment reconciles frozen acceptance and six generated preparation records across P9-C2 through P9-C6. See docs/PHASE_9_CLOSEOUT.md for the eleven open requirements, proposed owners and decision procedure. P9-C1 assignments and signed builds remain the first blocker. The local HOLD does not confer approval. External data transfers, paid AI, managed scopes and publication stay disabled.
