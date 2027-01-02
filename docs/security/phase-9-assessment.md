# Phase 9 security assessment preparation

Commercial launch remains **HOLD**. No assessor has signed off. This procedure keeps all evidence local.

## P9-C3 frozen source preparation

Independent review and dependency qualification are pending. Only local preparation is authorized. Use the P9-C1 manifest digest retained separately at freeze time. From the repository root on Windows with Git history, restored assets, PowerShell 7 and cached advisories, run `node scripts/release/qualification.mjs <trusted-manifest-sha256>`. Do not use a digest from an untrusted evidence folder.

The command verifies the archived source and frozen inputs, refreshes the local audit in memory and compares its component identities, versions, counts and input hashes against the frozen records. It writes only the generated preparation file in `.artifacts/qualification/<frozen-revision>/preparation.json`. Compare its revision, packet and inventory to the intended candidate. Preserve assessor notes separately. A failed refresh invalidates any earlier output for that run. The current checkout can contain newer preparation tools. Review the archived source referenced by the packet, not the current checkout.

| Area | Available locally | Required independent work |
| --- | --- | --- |
| Identity, authorization, ingress | Internal sign-in, isolation and private TLS observations | Review purpose boundaries, current authority and fail-closed behavior |
| Recovery, custody, release | Isolated recovery and launch hold | Confirm separate key control, signed provenance and operator authority |
| Privacy and mobile | Source references and deferred device protocol | Review retention, consent and both signed apps on authorized devices |
| Supply chain | Frozen package inputs and component IDs | Resolve native and deployed inventories, verify provenance and current advisory coverage |

The 234 NuGet, 432 npm and 131 hosted pub entries include repeated packages across projects. Cached NuGet checks and registry pin checks do not establish current advisory coverage. Six local Docker images describe staging only. Collect both mobile platforms' resolved native inventories and production image component lists when authorized. Review unknown components, advisory snapshot dates, exceptions, remediations and independent retests before accepting any results.

For an authorized future signed candidate matching this source, append `--check` to the same command. Use the signed evidence contract below with the frozen revision, frozen packet digest and inventory from preparation.json. The command reads the existing local evidence directory. Exit 2 indicates missing or incomplete review or scan evidence. Invalid signatures or inconsistent inputs are errors. Exit 0 in check mode confirms the supplied statements passed structural checks only. Verify the relationship between the signed candidate and the frozen source, complete native and image inventories, assessor independence and underlying report quality separately. No command requests a reviewer, submits packages, grants approval or enables launch.

## Prepare a review

1. Use a clean trusted checkout. For a new checkout assessment run `node --test scripts/release/*.test.mjs` and `node scripts/release/security.mjs`. Review the revision-named JSON file under ignored `.artifacts/security/`. Git blob bytes determine the SHA-256 values so checkout line endings do not affect the inventory.
2. Confirm HEAD and the proposed build source match. Regenerate on any source change. The packet covers selected control references and dependency inputs. Obtain resolved .NET dependencies, container digests, build provenance, a software bill of materials and signed artifact digests independently before candidate review.
3. Assign an independent reviewer and record authorized targets, review window, system owner and stop contact. Limit rehearsals to generated identities and owned disposable resources. No shared tenants, customer records, remote scans, live transactions, device installation, uploads or invitations.
4. Keep the original packet unchanged. Maintain the following separate review record in approved local storage. Exclude raw requests, credentials, private keys, customer data, receipts, photos and database dumps.

| Record | Required information |
| --- | --- |
| Scope | Source revision, packet digest, artifact digests, reviewer, independence declaration, authorized boundary, dates |
| Control | Packet control ID, expected behavior, observed behavior, sanitized evidence digest, result and limitations |
| Finding | ID, control ID, affected build, impact, severity rationale, owner, due date and containment |
| Retest | Finding ID, fix revision, new build digest, independent reviewer, date, result and residual risk |
| Decision | Open issues, blockers, reviewer signature and separate owner decision |

## Review priorities

- Confirm Customer, Seller, Admin and security sessions remain purpose-specific. Compare current-authorization checks across billing, originals, receipts, logout and replay. Check disabled managed scopes and external effects.
- Examine retention limits, media ownership, local secret access and consent withdrawal. The single-account custody rehearsal leaves independent operator access, lost-key recovery and rotation unverified.
- Check private TLS, recovery ordering, scheduler failure visibility, rollback and alert ownership. Review [operations](../modules/operations.md) alongside the generated evidence. Treat synthetic traffic as local evidence only.
- Review native secure storage and callbacks on signed builds when device testing resumes. Keep untested controls open.

Stop on unexpected disclosure, unintended effects or uncertain resource ownership. Preserve sanitized local evidence, isolate the affected test and escalate to the designated owner. Missing evidence, unresolved critical issues, absent independent approval or a changed candidate keep release blocked. No packet or review result enables publication.

## Offline evidence verification

Keep all records under ignored `.artifacts/security/`. Use a trusted clean checkout and local Docker Desktop with cached dependencies. Run `./scripts/test-security-assessment.ps1`, then `node scripts/release/evidence.mjs`, `node scripts/release/coverage.mjs` and `node scripts/release/infrastructure.mjs`. A verifier exit of 2 means incomplete evidence. Errors including invalid signatures stop verification. Discard earlier outputs after errors or source changes. No result authorizes release.

For each scope below, provide scope.json (exact UTF-8 bytes), scope.sig (raw detached Ed25519 signature) and scope.pem (public key). Obtain approved signer fingerprints separately from the files. Confirm reviewer independence, signer roles, key validity and revocation status with the owner before trusting results. Set MERCHORA_REVIEW_PIN, MERCHORA_ADVISORIES_PIN and MERCHORA_PRODUCTION_PIN to the corresponding lowercase SHA-256 of DER SPKI. MERCHORA_CANDIDATE_SHA256 must come from the separately verified signed build. Never place signing keys here.

All records require schema 1, scope, revision, artifact (candidate digest), issued and expires (UTC epoch milliseconds). Use lowercase SHA-256 for file digests. The following fields supplement the signed records.

- **review** requires independent true, decision accepted, unresolved 0, passed listing all nine control IDs once, packet digest of the regenerated revision JSON and report digest of review-report.pdf.
- **advisories** requires inventory from coverage.json and results keyed by nuget, npm, pub, android, ios and images. Each result requires unresolved and unknown zero, current true, snapshot digest and report digest of scan-FAMILY.json. Each scan names family, snapshot, artifact, transitive true and components with unique id, version and status clear. Match local IDs from dependencies.json including project paths. Native and image inventories and feed currency rely on the authorized scanner attestation. No online refresh takes place.
- **production** requires environment production, approved true and topology, objectives and report digests of topology.json, objectives.json and production-report.json. The topology must declare environment production, the same artifact and configurationDigests for all eight layers. The report includes evidenceDigests for all nine checks. See the [P9-C4 worksheet](../deployment/phase-9-infrastructure.md) for the templates and required manual evidence review. The report repeats artifact and topology, has zero errors and unresolved items and requires every check in scripts/release/infrastructure.mjs. Compare observed seconds, requestsPerSecond and concurrentUsers against agreed minima and p95Ms, restoreSeconds and dataLossSeconds against agreed maxima. The signed objectives must match [the approved P9-C1 policy](../../scripts/release/objectives.json). Report successful reads and writes as integer fields reads and writes, with aggregate requestsPerSecond no higher than their sum divided by seconds. Include devices entries with app (seller or customer), os (ios or android), major (integer), physical true, coldStartMs and screenResponseMs for every pairing. All supplied timings must meet the budgets. Local Docker observations cannot supply this approval.

The verifiers check statements and file bindings. The owner must still assess the underlying methodology, authorization, deployment identity and evidence quality.
