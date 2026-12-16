# Pure v2 wire and authority contract validation

Progression: [ADR 0033](../architecture/decisions/0033-disposable-v2-reference-receipt-persistence.md) now supplies separately tested unregistered completion reference/receipt/canonical-binding persistence. Its [runbook](v2-reference-receipt-persistence.md) records ten PostgreSQL cases and remaining runtime gates. The pure delivery evidence and limitations below describe ADR 0032 at delivery time.

Delivered under [ADR 0032](../architecture/decisions/0032-pure-v2-wire-authority-contracts.md), atop `c8b96ec`, 2026-12-16 on Windows/.NET 10. This runbook validates pure contracts only. It provisions no clients, roles, services or databases.

## Sources and checks

- [Contracts and syntax](../../services/platform/Merchora.Application/ReviewV2Contracts.cs), [wire parser](../../services/platform/Merchora.Application/ReviewV2Wire.cs) and [response validator](../../services/platform/Merchora.Application/ReviewV2Responses.cs).
- [Exact role mapping](../../services/platform/Merchora.Application/ReviewV2Roles.cs), [canonical bindings](../../services/platform/Merchora.Application/ReviewV2Canonical.cs) and [typed ports/checks](../../services/platform/Merchora.Application/ReviewV2Ports.cs).
- [Wire tests](../../tests/Merchora.Tests/ReviewV2WireTests.cs) and [authority tests](../../tests/Merchora.Tests/ReviewV2AuthorityTests.cs) use fixed time, generated synthetic IDs and no secrets or I/O.

```powershell
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
```

Executed locally: build zero warnings/errors; **321 cases pass, zero skips**, including **88 new v2 cases**. The existing deterministic CI selection includes them automatically. No new hosted CI, PostgreSQL, EF model, provider, browser, Node or native result is claimed. No environment blocker prevents this pure slice.

## Local canonical format and trust boundary

Format tags are `merchora-review-v2/command/1`, `merchora-review-v2/prospective-grant/1` and `merchora-review-v2/authority-context/1`. UTF-8 System.Text.Json bytes of the fixed ordered `{format,value}` representation feed SHA-256; property case/order is format-specific and distinct from wire DTOs. The command root deliberately uses `Client`/`Audience` property names, lowercase actor `issuer`/`subject`, and canonical zero GUID placeholders for inapplicable target kinds. Revisions/masks/ticks are invariant strings, GUIDs lowercase D, findings/sets sorted, timestamps normalized to UTC ticks. Wire JSON whitespace/property order never feeds the digest directly.

The fixed completion test vector is `9c2c8dc06290f98858e6ba066f9a0ec66ee08c4070e57064e0aec5b8c7119c73`. The test fixture defines every input; changes to the serialization representation require a new local format rather than silently changing format 1. Prospective/current authority digests are different pins and cannot substitute for one another or for a stored prior-format digest. Proof references can be deliberately replaced without changing the lifecycle operation hash; future commit-time resolution must still bind the new reference to that original operation/session/target and consume it atomically.

The mapper accepts already selected role strings, not JWTs. Caller facts, authority snapshots and attestations are trusted internal values, not credentials. Metadata checks do not validate issuer signatures or derive tenant/scope/human ownership. Candidate MFA facts retain their actual restricted profile and use an explicit two-minute step window bounded by source expiry and five-minute authentication freshness, strictly after a supplied denial boundary. No clock tolerance extends that step window. Future acquisition/resolution must prove those facts independently; the current legacy management authentication is not reused.

Buffered body bounds are 8192 bytes for completion/decision, 4096 lifecycle, 16 KiB contexts and 2 KiB receipts/errors, depth eight. Future transport must additionally enforce streamed/unknown-length bounds, raw-path policy, no-store headers, content types, authentication, rate limits and cancellation. A schema-valid context or receipt alone establishes no current authorization, effective completion, persistence, replay or remote reconciliation.

## Remaining gates

The [VRI matrix](../testing/versioned-review-lifecycle-api.md) records pure portions only; no complete row closes. All proposed [runtime gates](versioned-review-lifecycle-api.md) remain disabled/unimplemented. No new grant storage bits, migration, port implementation, attestation broker/consumption, input supplier authentication, decision writer, legacy cutover fence, outbox or worker exists in this slice. Shared Admin remains disabled with zero clients, production reasons empty and stores unpublished.

Next recommended request: minimal unregistered disposable public-reference/kind-specific-receipt and canonical-binding persistence, with narrow privileges, original-operation replay and concurrency/rollback tests. Actual policy/evidence, provenance/human enrollment, runtime/provider integration, physical-device/release and publication remain separate; Phase 1 remains open.
