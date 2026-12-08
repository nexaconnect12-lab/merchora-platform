# Risk register

| Risk / limitation | Impact | Required action |
| --- | --- | --- |
| Initial Docker-engine blocker resolved; live protocol/isolation/controlled-outage suite implemented | Graphical browser/TLS, key rotation and production failure modes remain unverified | Complete later application/release environment checks |
| Keycloak clients disabled; SMTP/social/session integration unconfigured | No usable end-user login flow yet | Configure/test in Phase 1; never claim realm JSON proves authentication |
| Admin realm disabled; OTP flow untested | Privileged access is not release-ready | Keep disabled until verified isolated MFA flow and secure ingress |
| Legacy StoreMemberships is preserved but inactive | Old string-key grants do not transfer; rolling back application code could reactivate old permissions | Inventory/review any legacy deployment before upgrade; never auto-backfill or roll back authorization blindly; remove legacy table only with a reviewed retention/migration decision |
| Store configuration is private and seller-authored with initial supported code lists | No public storefront, policy approval/history, branding/contact fields, exhaustive locale support or legal suitability verification | Render policy text safely; expand lists/schema deliberately; keep publication and staff administration in dedicated slices |
| Discovery pages/counts are live snapshots; production-scale query plans are unverified | Concurrent inserts/revocations can change traversal/counts; no stable snapshot or client UI is provided | Restart traversal for fresh results; validate load/query plans before production; implement seller client separately |
| Initial onboarding supports founding Owner only and one initial tenant per seller | Staff roles, transfer and additional-business creation are unavailable | Add explicit workflows and schema changes; never reinterpret onboarding retries as membership repair or verification approval |
| Draft/media contracts only | No durable drafts, uploads, gallery or photography | Implement in approved Phases 2–3 |
| Additive realm operations are not transactional | A failed request or concurrent administration can leave partial additive progress | Run preflight, avoid concurrent admin changes, inspect errors and rerun; conflicting settings are never overwritten |
| Schema/dependency readiness is deliberately conservative | Identity outages mark API unready even when some cached JWTs could validate; not every possible schema drift is fingerprinted | Keep liveness separate; review operational policies and required schema checks as contexts grow |
| Per-process rate limits; no durable audit/telemetry export | Insufficient production controls | Add before staged multi-instance deployment |
| No retention, deletion or backup automation | Production data protection incomplete | Define policies and exercise restoration before personal-data collection |
| Shared identity profiles have no deletion/unlink/reprovisioning workflow yet | Identity references persist after external account changes/deletion | Keep real app clients disabled for this development slice; define lifecycle semantics and retention before customer onboarding |
| Marketplace specifications and legal requirements evolve | Exports or compliance may become invalid | Verify authoritative requirements in relevant implementation phase |
| Production domains, hosting capacity, pricing and payments undecided | Commercial launch blocked | Owner decisions and readiness review in later phases |

No production, paid-provider, marketplace, billing or payment activation is authorized by this foundation task.
