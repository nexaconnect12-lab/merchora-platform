# ADR 0053: Staged source dependency guards and disposable cutover fences

Date: 2026-12-20. Status: implemented disposable staging after [ADR 0052](0052-genuine-source-provider-acquisition.md).

The owner authorizes S4 staged all-path dependency guarding and managed-source cutover in disposable resources, keeping managed scopes off until every applicable DEP path is guarded or fenced. This slice deliberately provides a fence-first disposition for the complete DEP-01–15 inventory. It does not enable any managed scope. Phase 1 Seller acceptance and P1-C3 owner closeout remain separate.

## Staging and fail-closed retirement

An unregistered owner tool accepts only a loopback `admin_disposable` PostgreSQL owner connection and an exact generated `review_it_<32hex>` schema. Only enumerated generated role names with that schema's suffix are eligible for retirement. It refuses memberships, inherited/owner/elevated authority and unrelated names. No shared database, provider, client or source is changed.

Staging first commits an immutable scope/run/role-inventory digest and a deny-only schema metadata companion. The deferred constraint requires that companion before the marker can commit. A dedicated schema is quarantined as a whole; this is not a shared-schema tenant rollout or an RLS design. Existing review/private/legacy adapter preflights and trusted source-fixture paths deny before receipt lookup or dispatch. A subsequent retirement transaction revokes table **and column**, sequence, function and schema privileges and sets the exact roles NOLOGIN. Only their owned database connections are terminated and their disappearance verified. Drained history is monotonic. Missing roles, cancellation, unsafe authority or retirement failure leave the committed quarantine off; no misleading whole-operation rollback or automatic recovery is promised. Exact inventory/run retries resume retirement, while changed bindings conflict.

Private immutable observations enumerate all 15 paths with exact required read/write/replay/receipt/restore/prepare/dispatch/callback/claim/send/settle/renew action sets. Duplicate, unknown, missing, blocked or incomplete observations cannot complete coverage. Inspection rechecks actual login/schema/table/column privileges, open connections and the companion marker. Observations are owner-supplied evidence records, **not independently verified activation attestations**. A complete report describes only the supplied finite inventory and observed fixture; it cannot certify an omitted external host or worker. There is no activation command, DI registration, enabled state or automatic path discovery. The database permanently constrains `Enabled=false, Epoch=1`; populated downgrade and history rewriting are refused.

## Guarded read validation

An unregistered SELECT-only managed read probe validates exact actor/scope/enrollment/generation/human bindings to an admitted source dependency set. It checks current normalized and authenticated root snapshots, admission state, assertion membership and latest source-event heads in addition to the existing independent reviewer authority, grants, case ownership, policy/input and exact original-operation receipt checks. Known completion contexts also check their completer's current dependencies. Missing, expired, withdrawn, substituted, unavailable or undecryptable facts fail closed. No receipt or original result substitutes for current actor authorization.

The initial private projection is buffered and discarded. Its transaction ends before the final pass. A fresh read-only repeatable-read transaction reauthorizes and rebuilds the result; a withdrawal committed before that snapshot denies the entire response. A withdrawal overlapping after that snapshot may linearize after the read. This validates database authorization at that point, not end-to-end acknowledgment or control of bytes already delivered. No hosted route accepts the probe and no role gains write/locking privileges.

## DEP dispositions in the owned source-only stack

| Inventory | Staged disposition and executed boundary |
| --- | --- |
| DEP-01 business reads | Public review host absent/fenced; separate unregistered actor/completer/receipt read probe guarded |
| DEP-02–05 completion, decision and lifecycle reads/writes/replays/receipts | Old review profiles quarantined, revoked, NOLOGIN and drained; controllers absent |
| DEP-06–09 broker, security sessions and both BFFs | Review/private session/broker profiles retired; no broker/BFF processes started, their routes unavailable |
| DEP-10–11 legacy reads/writes/internal/raw access | Legacy reader/writer/receipt and review profiles retired, adapter preflights deny |
| DEP-12 source acquisition/admission | Existing strict session/purpose/scoped source service remains guarded; trusted direct-fixture entry points fenced |
| DEP-13 supplier/input | Input/source private profiles retired; no supplier dispatch registered |
| DEP-14 outbox | Private outbox profile retired; no consumer/claim/send/settle worker started |
| DEP-15 renewal/recovery/restore | No renewal/restore host; retired credentials cannot reconnect; source manifests stay recovery-blocked |

These are real credential/connection/route fences in fresh resources, not execution of active BFF cache eviction, distributed quiescence, external delivery or every possible old binary. No existing shared process is stopped. The genuine gate repeats all eight provider phases and adds staged all-path retirement, route denial and current strict-source denial after withdrawal. Synthetic authority/source/consent fixtures remain independent of genuine provider credentials.

See the [runbook and evidence](../../deployment/staged-source-cutover.md). Full SAI-01–28, LBI-01–24, VRI-01–20 and real deployment DEP obligations remain open. Next recommended bounded request: source-bound completion-write/replay/receipt integration with locked actor dependencies and withdrawal-order tests in disposable resources; retain all other fences and keep managed scopes off. Real enrollment/consent, active BFF/worker integration, external invalidation/recovery/restore, operator activation and publication require separate work.
