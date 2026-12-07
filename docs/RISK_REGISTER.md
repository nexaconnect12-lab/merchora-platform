# Risk register

| Risk / limitation | Impact | Required action |
| --- | --- | --- |
| Initial Docker-engine blocker resolved; live protocol/isolation suite implemented | Graphical browser/TLS, key rotation and dependency-outage behavior remain unverified | Complete remaining environment-specific smoke checks |
| Keycloak clients disabled; SMTP/social/session integration unconfigured | No usable end-user login flow yet | Configure/test in Phase 1; never claim realm JSON proves authentication |
| Admin realm disabled; OTP flow untested | Privileged access is not release-ready | Keep disabled until verified isolated MFA flow and secure ingress |
| Membership model lacks parent tenant/store tables | Cannot safely expose onboarding/grants yet | Add aggregates, constraints and trusted grants in Phase 1 |
| Draft/media contracts only | No durable drafts, uploads, gallery or photography | Implement in approved Phases 2–3 |
| Existing public realm predates the corrected basic/profile/email scope import | Tokens could lack subject/profile claims when clients are eventually enabled | Apply a reviewed additive scope migration before enabling app clients; never delete the realm to refresh imports |
| Local readiness tests connectivity only | A reachable unmigrated DB may report ready | Add schema/dependency readiness before deployment |
| Per-process rate limits; no durable audit/telemetry export | Insufficient production controls | Add before staged multi-instance deployment |
| No retention, deletion or backup automation | Production data protection incomplete | Define policies and exercise restoration before personal-data collection |
| Marketplace specifications and legal requirements evolve | Exports or compliance may become invalid | Verify authoritative requirements in relevant implementation phase |
| Production domains, hosting capacity, pricing and payments undecided | Commercial launch blocked | Owner decisions and readiness review in later phases |

No production, paid-provider, marketplace, billing or payment activation is authorized by this foundation task.
