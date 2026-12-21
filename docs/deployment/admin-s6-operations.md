# Admin S6 external consumers and operational readiness

**Scope** covers one disposable consent withdrawal, one dedicated candidate client session and two independent SQLite stores. Managed scopes stay disabled. The [S4 release record](admin-s4-closeout.md) remains tied to its own revision. The [S5 informed ceremony](admin-s5-consent.md) supplies the genuine browser sessions.

## Reproduce

Use the [owned provider prerequisites](genuine-source-provider-acquisition.md), Node 24.19, restored .NET packages, Chromium and Docker. Run from the repository root.

```sh
dotnet build Merchora.slnx -c Release -m:1
node --test apps/seller-web/tests/source-provider-contract.test.mjs apps/seller-web/tests/source-delivery.test.mjs
node apps/seller-web/tests/run-source-provider-network.mjs --consumers
```

Require the twelve phases, a zero exit, a sanitized `SOURCE_CONSUMER_REPORT` and the cleanup marker. No operator supplies URLs, user IDs or secrets. Realms, client profiles, consent records and certificates are generated for this run only. The code-reuse negative test runs on the incident login in this mode so both measured sessions must be active before logout. The standard cutover and consent gates separately exercise all three code-replay denials.

The [recorded run](../testing/admin-s6-readiness.json) includes the sanitized report, version pins and phase names. Its input digest follows the [S4 Git input convention](../testing/identity-source-consent-invalidation.md#admin-s4-c-release-candidate). The evidence digest is run-specific and changes with new delivery tickets and credentials.

## What is verified

1. The [fixture controller](../../tests/Merchora.Tests/Live/SourceConsumerFixture.cs) starts a separate pre-cutover schema with review and legacy logins disabled. The scoped reader and materializer stay available until processing the exact committed withdrawal. A missing marker at this stage grants no managed access. No already quarantined schema is reopened.
2. Each [session consumer](../../apps/seller-web/tests/source-session-consumer.mjs) has its own process, authentication key and store. The harness indexes hashes of the actual generated browser cookies and stops one process before withdrawal. Local denial commits while that process is down. The active store cannot restore the stale candidate even before its index is purged.
3. The controller checks the encrypted tombstone and cohort, withdrawal operation, audit, receipt, target, scope and exact admission. It materializes one member using the bounded PostgreSQL adapter, stages quarantine and drains the retired roles including reader and materializer. The controller rechecks the off marker, companion, role access, current plan and recovery fence before delivery and settlement. No database lock spans a network call.
4. The [provider adapter](../../apps/seller-web/tests/source-consumers.mjs) uses the dedicated candidate ID token as the RP-initiated logout hint at the exact issuer endpoint. It has no realm-management bearer or account-edit method. Client-authenticated introspection must show both sessions active before the send, then the candidate inactive before expiry and the independent operator still active. Local authorization continues to enforce withdrawal even if an offline JWT remains parseable.
5. The [delivery ledger](../../apps/seller-web/tests/source-delivery.mjs) requires all three destinations. A single dispatch ticket has a 15-second lease. Upstream checks have five-second timeouts. There is no automatic resend. An unknown instance reply permits at most five fresh five-second receipt probes, including across coordinator reopen. The original ticket, target and committed consumer fence must match. Only that exact ticket can be recovered. Provider uncertainty remains blocked.
6. A session acknowledgment follows an atomic deny fence and deletion. The store rejects late insertion. A missing live instance blocks the projection even after settlement. The gate deliberately discards one reply, reloads the ledger, restores both processes, verifies receipts and rechecks both handles. Confirmation applies solely to this session and this withdrawal. Subject recovery stays blocked.

## Operational decision record

| Gate | Evidence required outside this fixture | Current decision |
|---|---|---|
| Identity and containment | Independent owner approval of source, policy text, lawful retention, dedicated subject or all affected scopes, client and session inventory | Open |
| Key custody | Versioned custody, independent rotation and compromise drill, issuer pins and retained verification material | Open |
| Restore | Independently retained checkpoint, complete audit and tombstone high-water, durable key history and restored instance inventory | Open |
| Cutover | Matching release evidence for every deployed audience, worker, store and legacy credential, actual backlog drain and scoped rollback plan | Open |
| Incident response | Named incident authority, independent reviewer, outage exercise and documented resolution of unknown effects | Open |
| Managed activation | Separate explicit owner decision after all preceding evidence | Blocked |

## Failure and recovery procedure

- **Failed send or lost reply.** Keep denial in place. Stop further sends on that ticket. Record the operation digest and destination in protected incident evidence. Inspect the exact receipt only under current authority. A favorable provider probe or expiry cannot cancel an old request. Escalate unknown provider outcomes and exhausted probes. Do not restore or reuse the subject.
- **Missing consumer or stale database.** Quarantine the instance, stop token release and compare the independent high-water against the restored ledger, tombstone, membership index, audit and role inventory. Require a forward-only restore rehearsal with no old session able to return. Rebuild from approved history under separate recovery authority. Never delete an obligation or clear the fence to resume.
- **Key loss or suspected compromise.** Stop delivery, isolate the affected purpose and preserve immutable evidence under the approved hold policy. Revoke the compromised credential through the accountable custodian. Require independently approved rotation and verification of old evidence before considering any recovery. A new key alone cannot adopt an old ledger.
- **Database outage or unavailable last operator.** Deny new use and record an incident through an independently authorized channel. Do not claim withdrawal committed until the authoritative audit and receipt are present. No emergency login or API bypass is provided.
- **Retention and cleanup.** Keep only the sanitized report for this generated run. Its evidence digest covers the private ledger checkpoint. The harness deletes only owner-verified disposable resources. Real retention, deletion, legal holds and backup custody require an approved schedule and independent records. Never attach tokens, personal mappings, raw assertions or SQLite files to tickets.

The rehearsal retains keys and the independent high-water in the running supervisor. Reopening the ledger and restarting individual stores are covered. Whole-supervisor disaster recovery, selective invalidation in deployed BFFs, broad provider account actions and real operator approval are unverified.
