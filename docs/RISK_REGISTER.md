# Risk register

| Risk / limitation | Impact | Required action |
| --- | --- | --- |
| Initial Docker-engine blocker resolved; live protocol/isolation/controlled-outage suite implemented | Graphical browser/TLS, key rotation and production failure modes remain unverified | Complete later application/release environment checks |
| Keycloak clients disabled; SMTP/social/session integration unconfigured | No usable end-user login flow yet | Configure/test in Phase 1; never claim realm JSON proves authentication |
| Admin realm disabled; OTP flow untested | Privileged access is not release-ready | Keep disabled until verified isolated MFA flow and secure ingress |
| Membership model lacks parent tenant/store tables | Cannot safely expose onboarding/grants yet | Add aggregates, constraints and trusted grants in Phase 1 |
| Draft/media contracts only | No durable drafts, uploads, gallery or photography | Implement in approved Phases 2–3 |
| Additive realm operations are not transactional | A failed request or concurrent administration can leave partial additive progress | Run preflight, avoid concurrent admin changes, inspect errors and rerun; conflicting settings are never overwritten |
| Schema/dependency readiness is deliberately conservative | Identity outages mark API unready even when some cached JWTs could validate; not every possible schema drift is fingerprinted | Keep liveness separate; review operational policies and required schema checks as contexts grow |
| Per-process rate limits; no durable audit/telemetry export | Insufficient production controls | Add before staged multi-instance deployment |
| No retention, deletion or backup automation | Production data protection incomplete | Define policies and exercise restoration before personal-data collection |
| Shared identity profiles have no deletion/unlink/reprovisioning workflow yet | Identity references persist after external account changes/deletion | Keep real app clients disabled for this development slice; define lifecycle semantics and retention before customer onboarding |
| Marketplace specifications and legal requirements evolve | Exports or compliance may become invalid | Verify authoritative requirements in relevant implementation phase |
| Production domains, hosting capacity, pricing and payments undecided | Commercial launch blocked | Owner decisions and readiness review in later phases |

No production, paid-provider, marketplace, billing or payment activation is authorized by this foundation task.
