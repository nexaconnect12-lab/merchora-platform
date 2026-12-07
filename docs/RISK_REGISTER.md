# Risk register

| Risk / limitation | Impact | Required action |
| --- | --- | --- |
| Initial Docker-engine blocker resolved; full integration checklist still incomplete | Local startup and migration pass, but complete authentication/isolation is unverified | Complete real PKCE/JWT and PostgreSQL isolation tests |
| Keycloak clients disabled; SMTP/social/session integration unconfigured | No usable end-user login flow yet | Configure/test in Phase 1; never claim realm JSON proves authentication |
| Admin realm disabled; OTP flow untested | Privileged access is not release-ready | Keep disabled until verified isolated MFA flow and secure ingress |
| Membership model lacks parent tenant/store tables | Cannot safely expose onboarding/grants yet | Add aggregates, constraints and trusted grants in Phase 1 |
| Draft/media contracts only | No durable drafts, uploads, gallery or photography | Implement in approved Phases 2–3 |
| SQLite and offline signing-key tests do not prove PostgreSQL or Keycloak/JWKS interoperability | Integration defects could remain | Execute real dependency and Keycloak token tests |
| Local readiness tests connectivity only | A reachable unmigrated DB may report ready | Add schema/dependency readiness before deployment |
| Per-process rate limits; no durable audit/telemetry export | Insufficient production controls | Add before staged multi-instance deployment |
| No retention, deletion or backup automation | Production data protection incomplete | Define policies and exercise restoration before personal-data collection |
| Marketplace specifications and legal requirements evolve | Exports or compliance may become invalid | Verify authoritative requirements in relevant implementation phase |
| Production domains, hosting capacity, pricing and payments undecided | Commercial launch blocked | Owner decisions and readiness review in later phases |

No production, paid-provider, marketplace, billing or payment activation is authorized by this foundation task.
