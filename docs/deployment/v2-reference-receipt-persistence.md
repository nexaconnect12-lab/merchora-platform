# Disposable v2 reference, receipt and binding validation

Progression: [ADR 0034](../architecture/decisions/0034-isolated-v2-business-review-reads.md) now registers only a separate generated business JWT/SELECT-only read host with scoped review/completion contexts and original-actor known receipts. No writer registration follows. The [read runbook](isolated-v2-review-reads.md) records TestServer/generated RSA + PostgreSQL evidence and the separate genuine provider/network gate. Earlier evidence below retains its delivery-time boundary.

Scope: [ADR 0033](../architecture/decisions/0033-disposable-v2-reference-receipt-persistence.md), atop `f57fa7c`, 2026-12-16 on Windows/.NET 10.0.11 and owned `postgres:17.7`. This is unregistered completion persistence, not a migration/activation runbook for shared data.

## Execute only the disposable gate

```powershell
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Executed: build zero warnings/errors; **321 deterministic cases**, **ten v2 PostgreSQL**, **12 existing review PostgreSQL**, **eight command API/PostgreSQL** and **eight legacy persistence/read PostgreSQL** cases pass, zero skips. EF has no pending model changes; JavaScript runner syntax passes. CI runs the new gate separately; no hosted result is claimed. No provider/browser, Node application build/test or native gate was rerun. No environment blocker remains.

The existing label-checked helper starts a fresh loopback PostgreSQL container, no volume, random credentials in memory/environment and `admin_disposable`. Every case creates only generated `review_it_<32hex>` schemas and matching NOINHERIT Reader/Completion/Input/Lifecycle logins. Only owned generated roles receive explicit grants. Raw SQL/assertion/private diagnostics stay in a bounded driver buffer; emitted output is restricted to case names/statuses, fixed categories, source lines and SQLSTATE. All owned containers are removed; cleanup failure fails the gate. Never reuse a shared database/owner connection as a runtime fallback.

## Sources and executed scenarios

[Model](../../services/platform/Merchora.Infrastructure/ReviewV2PersistenceModel.cs), [migration](../../services/platform/Merchora.Infrastructure/Migrations/20261216152607_ReviewV2ReferenceReceipts.cs), [adapter extension](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Store.cs), [privileges](../../services/platform/Merchora.Infrastructure/ReviewPersistencePrivileges.cs), [ten tests](../../tests/Merchora.Tests/Live/ReviewV2PersistenceDatabaseTests.cs) and [driver](../../scripts/test-review-persistence.mjs).

1. One canonical reservation/completion/audit/receipt; persisted semantic command and observed current/prospective authority pins match pure evaluators. Minimal receipt passes the v2 wire validator; public projection contains only criterion code and public reference.
2. Two concurrent exact operations yield one commit and one identical replay; changed completion, other actor, missing/foreign target and unknown known-operation lookup cannot disclose or create another result.
3. Original current-Read replay/receipt survives policy retirement, input/reference revision change and loss of Complete. New work cannot use replay permission; current Read revocation denies access without deleting history.
4. Missing, stale and wrong-digest mappings, internal evidence IDs used as public handles and foreign case lookup reject with no operations. Every selected handle must map to the current exact case/input evidence ID/version/digest/code.
5. Actual four-login privilege checks; no runtime can mint/change public references, edit/delete receipt pins, read audit or execute trigger functions directly. Input/Lifecycle cannot read v2 receipts. Added column authority is detected as unsafe.
6. Actual audit-insert and receipt-insert trigger faults roll back all four records/reservation, return no successful receipt, and allow explicit same-operation retry once the fault is removed.
7. Concurrent different operations sharing one completion ID leave exactly one full result; the loser leaves no reservation/audit/receipt. Cross-format operation collisions work in both directions; old five-field completion receipts are not reclassified as v2.
8. Actual lock waits observe committed grant revocation, expired supplied authentication and changed input revision, with zero writes.
9. Real two-second lock timeout and caller cancellation leave no reservation; exact explicit retry commits once with an input revision above 2^53 preserved in storage/readback.
10. Empty-projection Down/up/reapply preserves prior completion/reservation/business rows, with explicit fixture-owner grant reprovisioning after object recreation. Forged receipt digest parents and immutable projection mutation reject. Populated Down fails atomically and retains both projections and original ledger/audit/completions.

## Operational boundary

References are trusted fixture-owner mappings, not collected evidence, source authorization or a supplier service. Runtime never provisions missing mappings. They are immutable per exact input revision; new input without a complete reviewed map stays unavailable for v2 completion. A public handle conveys no authority. Internal evidence metadata and canonical pins stay outside the returned reference/receipt projections.

The receipt stores wire contract 2, command format 1 and authority format 1; reservation kind stays 1. Command hashing uses [ADR 0032](../architecture/decisions/0032-pure-v2-wire-authority-contracts.md), not raw JSON/JSONB or the old internal snapshot digest. Authority pins describe the completing authority observed under locks; replay compares original immutable command facts and current Read, not changed authority pins. The caller is a trusted business-purpose fact supplied by tests; signatures, token acquisition and real human/provenance approval are not established. No candidate authentication is rewritten into a management token.

Reader gains SELECT on the two new projections; Completion gains the same SELECT plus receipt INSERT. Neither gains audit SELECT or mutable history. Input/Lifecycle grants do not expand. Receipt binding triggers are invoker-only with fixed `pg_catalog` search path and parameterized schema-qualified parent queries, no SECURITY DEFINER. Database default system/temporary privileges remain outside this table/column policy.

No shared migration or client/configuration change occurred. EF migration regeneration attempted a credential-free default metadata check, which failed authentication; no shared data was read or changed. Actual migrations/roles/rollback executed only in owned generated resources. Downgrade of populated v2 projections is deliberately blocked; do not use deletion or trigger removal to bypass it. A code rollback retains schema/history until a separately reviewed recovery/retention procedure exists.

No v2 full context/endpoint/DI/BFF, authority/proof/supplier port implementation, stored decision grants, decision writer/audit/kind 4, lifecycle v2 receipts/attestation consumption, outbox/worker or legacy read/write cutover is delivered. Legacy callers can still use their unchanged separately authorized paths; these projections do not revoke them. Shared Admin stays disabled with zero clients, production reason criteria empty and stores unpublished. Partial [VRI evidence](../testing/versioned-review-lifecycle-api.md) closes no whole row; Phase 1 remains open.

Next recommended request: isolated v2 business-review authentication and read-only scoped review/completion-context/known-operation receipt API against generated identities and this SELECT-only projection. Write registration, real policy/evidence/human/source/operator enrollment, shared activation, physical-device/release and publication remain separate.
