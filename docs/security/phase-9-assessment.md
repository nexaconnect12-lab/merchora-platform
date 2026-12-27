# Phase 9 security assessment preparation

Commercial launch remains **HOLD**. No assessor has signed off. This procedure keeps all evidence local.

## Prepare a review

1. Use a clean trusted checkout. Run `node --test scripts/release/*.test.mjs` and `node scripts/release/security.mjs`. Review the revision-named JSON file under ignored `.artifacts/security/`. Git blob bytes determine the SHA-256 values so checkout line endings do not affect the inventory.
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
