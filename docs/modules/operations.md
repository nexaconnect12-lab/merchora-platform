
## Phase 9 · Operations slice 1 — Docker runtime hardening

Read-only API and gateway containers run as app without Linux capabilities, with bounded temporary storage, diagnostics disabled and no privilege escalation. Process limits, private ingress headers and restart provisioning passed the full staging drill. Encrypted retention follows.

## Phase 9 · Operations slice 2 — Encrypted local recovery points

The Windows staging runner encrypts the PostgreSQL archive and private original with AES-256-GCM. DPAPI protects each file key under the current user. The newest three verified generations are retained outside Git. Rotation, failed recovery and tampering tests passed. Identity disaster recovery follows.

## Phase 9 · Operations slice 3 — Identity-provider disaster recovery

The generated Keycloak realms use a dedicated PostgreSQL service. During the drill the original provider stops and an encrypted dump restores into a new database. A replacement provider starts without realm import. Fresh browser sessions match the original Customer subject and Seller billing projection. Monitoring follows.

## Phase 9 · Operations slice 4 — Private staging monitoring

The local monitor records status codes, timing and transitions without response bodies. During a controlled identity outage, liveness returned 200, readiness returned 503 and anonymous access remained 401. The system recovered to healthy. Bounded load validation follows.

## Phase 9 · Operations slice 5 — Bounded HTTPS load acceptance

Four workers verified 48 mixed Customer account, Seller billing and expected cross-purpose denials with zero errors. Local p50 was 9 ms and p95 was 14 ms. These are smoke measurements, not production capacity targets. Independent cold recovery follows.
