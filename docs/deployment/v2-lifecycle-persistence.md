# Disposable v2 lifecycle persistence validation

Delivered under [ADR 0042](../architecture/decisions/0042-disposable-v2-lifecycle-persistence.md), atop `1c55dd1`. This is an owned-resource database validation runbook. It does not enable a security API/BFF, broker, source service or external reconciliation worker.

## Build and owned execution

```powershell
dotnet build Merchora.slnx -c Release --no-restore --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
node scripts/test-review-persistence.mjs --lifecycle --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Docker must be running. Drivers generate labelled, loopback-only ephemeral PostgreSQL containers without persistent volumes. They inject generated credentials through private process environments, migrate only owned schemas, create fresh NOINHERIT roles and retain only fixed case names/failure categories. Label/name/schema/role ownership is verified before cleanup. Never substitute shared connection strings or real identities. No shared `.env`, provider configuration or host trust is changed.

Executed: Release build zero warnings/errors; no pending EF model changes; **430 deterministic tests passed**, zero failed/skipped. PostgreSQL: **19 lifecycle + 12 internal policy/lifecycle + 10 reference/receipt + 23 v2 business API + 8 Admin commands + 8 verification = 80 passed**, no skips. Every driver reported successful removal of its owned container. An initial migration syntax error and an exact exception-type assertion were corrected before these passes; no environment blocker remains.

Static review: 32 intended files (18 Markdown, 13 C#, one fixture driver), 351 resolving relative links, 19 registered live cases, unchanged LBI-01–24/VRI-01–20 IDs and passing credential-pattern/whitespace checks. Shared Admin remains disabled with zero clients, production reasons stay empty and security/attestation startup rejection is unchanged. No API/Application/provider configuration, dependency, credential or generated build output is included.

## Storage and privilege boundary

The [model](../../services/platform/Merchora.Infrastructure/ReviewV2LifecycleModel.cs), [migration](../../services/platform/Merchora.Infrastructure/Migrations/20261217122232_ReviewV2LifecyclePersistence.cs), [SQL guards](../../services/platform/Merchora.Infrastructure/Migrations/ReviewV2LifecyclePersistence.Guards.cs) and model snapshot are additive. Twelve new tables retain private sessions/secrets, source/containment/subject roots, current review pins, challenges, candidate roots, operator steps, original receipts, proof consumption and denial effects. They have bounded cipher/private payloads, exact generation parents, one root per challenge, one consumption per reference and unique lifecycle revision/effect identities. Populated Down refuses deletion; empty Down/up preserves prior business/review/legacy history.

| Generated profile | Allowed storage authority / boundary |
| --- | --- |
| LifecycleV2 | Current roots/proof/session metadata, normalized lifecycle updates, append-only operation/audit/receipt/consumption/effects, deny epochs and unused proof withdrawal. No session-secret SELECT, grant expansion, business status/settings writes or external I/O. |
| Session | Separate encrypted session-secret insert/read and minimal current-session epoch/revocation metadata. No proof, audit, lifecycle, grant or outbox access. |
| Broker | Restricted session/source facts and challenge/root/step insert/withdrawal; immutable ciphertext/bindings. No session-secret SELECT or lifecycle dispatch. This supplies no authentication ceremony or admission service. |
| Source | Current source-pin SELECT only. No unaudited source replacement/withdrawal shortcut. |
| Outbox | Minimal effect/containment/subject projections, lock-marker privileges and effect version/state CAS. No raw proof/session/audit/grant access, target editing, deletion, root clearing or restoration. |

The five earlier profile permissions remain unchanged. Provisioning uses explicit fixture owner calls only; requests/migrations never create roles. Validation examines effective privileges across tables/columns, memberships, ownership, schema/database CREATE and executable functions. Definer triggers only validate fixed-schema relationships/locks; they are not callable management APIs. Tests reject overgranting session secrets to LifecycleV2 and attempts to read audits, mutate grants/history, create tables or invoke guard functions.

[Private envelopes](../../services/platform/Merchora.Infrastructure/ReviewV2PrivateCodec.cs) use supplied independent 32-byte keys, purpose derivation, random AES-GCM nonce/tag and bound record identity/generation/expiry. Wrong key/purpose/AAD and ciphertext bit changes reject; plaintext buffers are cleared. AAD uses PostgreSQL microsecond precision, while encrypted/session facts retain their original UTC ticks and canonical hashes. Rounded-down metadata deadlines are enforced conservatively; sub-microsecond round trips pass without rewriting candidate or session facts. Production key distribution, retention, backup deletion and recovery remain owner gates. Session records contain synthetic private material only, not actual acquired provider tokens.

## Transaction, replay and denial evidence

[Lifecycle storage](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Lifecycle.cs) owns its transaction and creates the consumption unit of work from that same live DbContext transaction. There is no external resolver/transaction injection point. Operation → scope → canonical authorities → subject/containment → enrollment → ordered session/source/challenge/root/step locks serialize state and proof use. Current session pin/provider sid, candidate session, current source epoch, ciphertext, exact revision/generation, prospective typed decision grant and saved independent review are rechecked after waits. Exact replay precedes fresh proof/action requirements while retaining current scoped original-actor access. Internal/other-family history conflicts rather than becoming a v2 receipt.

The [19 live cases](../../tests/Merchora.Tests/Live/ReviewV2LifecycleDatabaseTests.cs) exercise all four activation steps, Suspend/Revoke, exact concurrent replay and competing operations, immutable/single-use consumption, lock-wait expiry, committed session/source withdrawal, changed prospective decision permissions, legacy writer/operation fencing and forged parent rejection. Audit, receipt, consumption and outbox fault injection rolls back normalized state, history, epochs, fences and unused proof withdrawal. Current existing business SELECT-only reads lose access immediately after DB suspension. Self-Revoke returns its initial receipt then loses ordinary replay access. Shared-subject provider work outside covered scope stays Blocked while local denial and local session obligation commit.

Deferred constraints require matching kind-3 operation/audit/enrollment/authority/revision, exactly the required proof count, exact generation parents and all approved denial obligations with a subject fence. Effect triggers independently bind the issuer/subject, event, generation, denial revision, containment root and approved effect/destination; a forged unrelated provider subject is rejected. Session/proof inserts share the subject fence, preventing late minting after denial. No old receipt/private intent is converted or deleted.

[Outbox storage](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Outbox.cs) takes an original obligation ID and expected version, locks the current subject/containment and applies the [pure state contracts](../deployment/pure-v2-lifecycle-contracts.md) through one actual conditional UPDATE. Two competing claims produce one winner. Counters/backoff survive new adapter instances; stale root versions and late lease settlement reject. Unknown/favorable-probe state keeps recovery fenced; the database refuses subject-fence clearing while any required subject effect remains unsafe/unverified. Same-subject managed generation registration also rejects while fenced. These are database state tests, not worker/provider success.

## Remaining gates and next request

Source/challenge/root/step facts and identity/human consent mappings are owner-provisioned synthetic fixtures. Real signatures, source enrollment/acquisition and audited source withdrawal across **all** managed business/security authorization paths remain unimplemented. Tests prove the lifecycle consumer observes a changed source row under locks; they do not establish a runtime source-invalidation workflow. The Source profile cannot write one. Broker admission/20-and-100 capacities, real candidate PKCE/state/nonce/MFA callbacks, private service transport and security/candidate session acquisition remain later integration work.

No HTTP/DI/security flag, confirmation route/UI, genuine Keycloak/browser/TLS/YARP lifecycle gate, provider-management permission/call, business SQLite session deletion/multi-instance acknowledgment, active fence clearing or actual human operation is added or executed. Outbox postcondition/quiescence evidence is supplied synthetic data. No provider endpoint or management credential is selected. Database authority/session epochs and external reconciliation are different facts; original receipts never assert logout success. Actual activation/recovery/key/retention/restore gates remain open.

This adds partial PostgreSQL evidence to LBI-04/09–19/22/23 without closing any full LBI or VRI row. See the [matrix](../testing/isolated-v2-lifecycle-broker-reconciliation.md). Next request: isolated generated v2 security-purpose lifecycle authentication/context/transition/known-operation API and transaction-bound private session/attestation integration against this owned persistence. Keep candidate/BFF acquisition, audited source invalidation and external provider/session workers separately gated. Phase 1 remains open.
