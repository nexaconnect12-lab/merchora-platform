# Phase 9 · P9-C4 infrastructure qualification

**Preparation only. Commercial launch stays on HOLD.** No production access, traffic, credential use, notification, data transfer, paid AI or publication is authorized. The source freeze is unsigned. Roles, signed artifacts, physical acceptance and independent review are still pending.

## Reproduce the local packet

Run `node scripts/release/prepare-infrastructure.mjs <trusted-manifest-sha256>` from the repository root. Use the digest recorded independently at [P9-C1](../PHASE_9_CLOSEOUT.md). This needs the local Git objects and the original ignored freeze directory. The command checks the Git archive, manifest, objectives, evidence hashes, staging identity, outage sequence and recovery. It requires no running Docker services or network access.

Read `.artifacts/qualification/554d08f660f87fc21378e7b08fadaeeb41ad2ea2/infrastructure.json`. Regeneration replaces only this generated packet. Disregard earlier output if verification fails. Do not edit the frozen inputs or store operator results in the generated packet.

The frozen desktop run recorded six local image identities and 48 smoke requests with zero errors and p95 of 13 ms. Health observations included a gateway interruption, readiness loss while guest access stayed denied, and recovery. Samples are separate probes. They do not establish continuous availability, recovery time or data loss. The earlier paced read test does not establish mixed workload capacity.

## Future qualification worksheet

Proceed only after separate authorization and the preceding checkpoints. Assign operations, incident and rollback owners and record candidate digest, environment, UTC start and stop, observer and evidence digest for every check. Keep credentials, identifiers, private routing details and raw events outside this worksheet. Use dedicated synthetic records and simulated commerce. Keep live effects disabled.

| Check | Required observation | Stop or recovery action |
| --- | --- | --- |
| privateIngress | Private TLS and route boundaries, guest denial and private object protection | Drain affected routes on exposure |
| identity | Correct issuer and purpose, expired session denial, logout and sign-in after provider recovery | Keep protected routes drained on identity failure |
| tenantIsolation | Matching owner access and foreign denial before and after restore | Stop immediately on disclosure |
| migration | Scoped grants, compatible schema and reconciled reference counts | Halt promotion on drift |
| rollback | Previous build and compatible data restored with acknowledged writes preserved | Stop writes and reconcile before reopening |
| restore | Independent off-host recovery of identity, database and private objects with separate key custody | Quarantine incomplete restores |
| failover | Readiness loss removes a failed instance and healthy capacity recovers without duplicate writes | Hold traffic when health or reconciliation is uncertain |
| alerts | Time detection, delivery, acknowledgement, escalation and recovery against assigned responsibilities | Stop if nobody owns response |
| mixedLoad | Qualified synthetic workload, exact operation counts, latency and device observations | Stop for errors, unexpected effects, excessive load or authorization loss |

Measure restore time from declared interruption through verified service and data recovery. Measure data loss from the last acknowledged source write to the latest contiguous acknowledged write present after recovery. Reconcile ledger, identity, private media digests and order references independently. Require recovery within 1,800 seconds and loss within 300 seconds. Do not infer either from probe spacing.

Use the [approved objectives](../../scripts/release/objectives.json). At the minimum 1,800 seconds and 50 requests per second, record 72,000 successful reads and 18,000 successful writes with 64 or more concurrent users. Maintain the 80/20 mix, zero errors and p95 at most 500 ms. Count real application operations separately from health probes and authentication setup. Preserve normal quotas, including the catalog limit. Reconcile retries and resulting business effects. Attach [physical timing records](../testing/release-devices.md) for both apps on both platforms. No workload is executed by this command.

## Later offline evidence check

Copy the blank topology and report templates to separate approved local records only when preparing actual observations. Use the [signed production evidence contract](../security/phase-9-assessment.md). Each configurationDigests entry names a layer and contains the lowercase SHA-256 of its approved configuration record. Each evidenceDigests entry names a check and contains the lowercase SHA-256 of the associated observation record. An operator must verify those underlying files, configuration, signatures, reviewer authority and target identity separately. Staging image hashes cannot substitute for production records.

Append `--check` to the preparation command to check locally supplied signed evidence for the frozen revision. Exit 2 means missing or incomplete qualification. Invalid signatures, altered frozen files and malformed evidence are errors. A successful check validates signed statements and format only. No result closes the checkpoint or authorizes rollout.
