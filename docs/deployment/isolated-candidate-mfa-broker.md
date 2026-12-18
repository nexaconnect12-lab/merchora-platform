# Isolated candidate MFA broker

Delivered under [ADR 0045](../architecture/decisions/0045-isolated-candidate-mfa-broker-acquisition.md), after `adbd55e`. This is an Admin workstream slice; follow the independent [Seller acceptance report](../PHASE_1_ACCEPTANCE.md) for Phase 1.

## Build and owned validation

```powershell
dotnet build Merchora.slnx -c Release --no-restore -m:1 --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
npm test --prefix apps/seller-web
node scripts/test-review-persistence.mjs --candidate-broker --no-build
node apps/seller-web/tests/run-review-v2-security-network.mjs --candidate-broker
node apps/seller-web/tests/run-review-v2-security-network.mjs
node apps/seller-web/tests/run-review-v2-network.mjs
```

Build before starting the network runner; Windows locks the running host assemblies. Do not rebuild over an active fixture. A corrected sequential Release build is required after any such failure. Run browser gates sequentially and retain all original failure evidence.

The candidate mode provisions only fresh labelled Docker resources, generated Keycloak realms/users/TOTP seeds, short-lived private TLS and an owned PostgreSQL schema/roles. It gives the candidate client its own generated secret and only its exact additional callback. No shared `.env`, realm/client or database change is needed. The new independent `candidate-attestation` CI job runs the broker/database and genuine acquisition gates; adding it does not make Admin a Seller phase-exit dependency. Hosted execution must be observed separately.

## Independent profiles

| Setting / boundary | Required value or behavior |
| --- | --- |
| `ReviewV2:CandidateBrokerEnabled` | Off by default; only generated VerificationTesting profiles; excludes security lifecycle, business and legacy hosts in the same process. |
| Existing fixture/issuer/scope/private certificate fields | Same exact generated-only validation as the private security host. No proxy certificate header or developer identity bypass. |
| `ReviewV2:CandidateOrigin` | Exact HTTPS localhost origin/high port, distinct from private listener; no path/query/credentials. |
| `ReviewV2:CandidateSecret` | Generated 64-hex confidential candidate client secret; distinct from proof/state/certificate keys. Owned fixture candidate secret is independent of operator clients. |
| `ReviewV2:CandidateProofKey` | Existing 32-byte proof key for lifecycle-consumable roots/steps. |
| `ReviewV2:CandidateStateKey` | Separate 32-byte key/purpose for encrypted cookies, nonce and PKCE state; cannot equal the proof/client/certificate secret. Retain it across any restart that must recover pending challenges. |
| `ReviewV2:CandidateCa` | Bounded generated public CA; trust restricted to the exact identity origin/process HTTP clients. No OS trust installation. |
| `ConnectionStrings:ReviewV2CandidateBroker` | Exact owned high-port PostgreSQL `admin_disposable`, `review_it_<id>`, `review_brokeracquisitionv2_<id>` and generated password; actual privileges validated at startup and each transaction. |
| `ConnectionStrings:ReviewV2SecurityReads` | Existing exact narrow reader profile participates in generated private-profile validation; never a writer or owner fallback. |

## Closed operations

| Channel | Operation | Effect |
| --- | --- | --- |
| Pinned service mTLS + current security JWT/session | `POST /private/candidate-broker/enrollments/{id}/challenges` | Existing closed v2 MFA-action command, at most 4096 bytes. Its incoming reference is a placeholder, not trusted proof. Returns only version + random challenge handle. |
| Browser TLS | `GET /candidate/challenges/{handle}` | Current-bound generated consent screen and private cookie; no challenge/root/step/transition creation. |
| Browser TLS + exact Origin/action CSRF/cookie | `POST /candidate/authorize` | Unchecked consent must be deliberately selected; one durable start claim and safe 303 to fixed issuer/S256/full-MFA auth. |
| Browser TLS + state/cookie | `GET /candidate/callback` | One durable callback claim, fixed code exchange, exact signed access/ID verification and atomic candidate session/root insertion. No lifecycle dispatch or active grant. |
| Browser TLS | `GET /candidate/complete` | Generic completion only; no subject, token, source/human data or proof handle. |
| Pinned service mTLS + original current operator/session | `POST /private/candidate-broker/challenges/{handle}/steps` | Closed JSON `{ "replace": false }` or deliberate true. Derives one action/operation/source/session-bound MFA reference; never changes semantic fields. |
| Browser TLS + exact Origin/cancel CSRF/cookie | `POST /candidate/cancel` | Withdraws its root and unused steps, advances its candidate session epoch; preserves consumed history/receipts and unrelated operator sessions. |

Browser listener cannot dispatch private paths. Private listener cannot serve candidate browser endpoints. Case/percent path aliases and unpermitted queries, unsupported methods/fields, duplicate JSON/form fields, bad media/UTF-8, absent/foreign Origin/cookie/session and wrong JWT purposes reject. Callback permits only one state/code/issuer and optional provider session-state field. Errors are generic/no-store; no return URL or proof/source/actor/grant override is accepted.

Creation/callback/derivation use the same canonical authority/target/session/source lock ordering as lifecycle consumption, plus bounded broker admission/operation coordination. No provider HTTP happens inside a database transaction. A callback failure after code redemption is uncertain private work, not permission to silently exchange again or create another operation. Explicit cancellation/new preparation preserves the original semantics. The proof handle may be deliberately replaced before consumption; committed operation recovery remains the lifecycle receipt API.

## Evidence and known corrections

Local evidence: Release build zero warnings/errors, EF consistency, **455 deterministic .NET tests** (25 new signed/profile cases), **110 PostgreSQL cases** (10 new broker + 100 regressions) and **44 Seller web/fixture Node tests**. Genuine candidate mode executes nine security/acquisition phases, with separate fixed nonce/target denial markers, genuine password/TOTP/PKCE callback and original-operation lifecycle recovery. Versions: Keycloak 26.4.7, PostgreSQL 17.7, Chromium 159.0.8154.6. Final candidate mode passed all nine phases and owned cleanup. Independent default-security mode passed eight phases and read-only mode passed seven, each with owned cleanup. Never infer hosted success from registration of the CI job.

Ten broker database cases cover read/callback no-dispatch, borrowed sessions/cookies, concurrent one-shot start/callback, separate root/step/consumption, wrong target/purpose/staleness, deliberate reference replacement, withdrawal before and after consumption, current source/operator denial, same-actor cross-purpose session denial, actual SELECT privilege loss/unavailability, root/session rollback, encryption/quota and actual SQL privilege checks. These direct candidate facts are synthetic. The genuine gate separately exchanges real candidate access/ID tokens; it starts with no fixture-created candidate session or MFA root.

Corrections retained in the evidence: issuance must evaluate the newly issued handle while retaining the original canonical binding; canonical base64url nonce syntax applies in unit fixtures; Playwright API-request helpers need explicitly scoped CA trust; nonce tampering must target the actual consent redirect because routed redirects skip later request interception; native form Origin requires same-origin policy on the consent page while callbacks remain no-referrer. A build attempted over a live Windows fixture encountered file locks; the subsequent sequential build passed after owned host shutdown. No check failure is counted as a pass.

## Privacy, cleanup and remaining gates

Tokens stay in transient server memory during exchange; encrypted PostgreSQL challenge state contains only the bounded verifier/nonce/cookie and verified operator binding. Candidate sessions/roots retain minimal verified metadata. No password, raw provider sid, token, private source/human facts or proof reference enters browser HTML/storage or diagnostics. Proof references return only on authenticated private step calls. State/proof keys are distinct; the acquisition role cannot read session secrets, audit or business data, change grants/status, insert lifecycle receipts or run DDL.

Owned hosts stop before marker-checked removal of known PFX files; Docker and artifact cleanup verifies labels/path/owner. Failure or cleanup errors remain failures. No shared migration, client activation, trust-store installation, real reviewer decision or publication occurs.

Consent/source/human policy roots, identity BindIdentity and operator local sessions remain owner fixtures. Candidate tokens are genuine for MFA acquisition, but real source enrollment/provenance and all-path invalidation remain unproved. No provider logout, distributed session invalidation, quiescence, security confirmation BFF, actual criteria/human approval, key custody/retention/restore or production cross-host isolation is delivered. Loopback ports do not isolate cookies. All full LBI/VRI/operator gates remain open in Admin, independently of the fixed Phase 1 foundation boundary.

Next Admin task: isolated security confirmation projection and lifecycle BFF intents using broker-bound steps, deliberate confirmation and original-operation recovery. Keep real sources, external workers and activation separately gated.
