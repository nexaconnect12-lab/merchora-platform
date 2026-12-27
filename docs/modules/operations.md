
## Phase 9 · Operations slice 1 — Docker runtime hardening

Read-only API and gateway containers run as app without Linux capabilities, with bounded temporary storage, diagnostics disabled and no privilege escalation. Process limits, private ingress headers and restart provisioning passed the full staging drill. Encrypted retention follows.

## Phase 9 · Operations slice 2 — Encrypted local recovery points

The Windows staging runner encrypts the PostgreSQL archive and private original with AES-256-GCM. DPAPI protects each file key under the current user. The newest three verified generations are retained outside Git. Rotation, failed recovery and tampering tests passed. Identity disaster recovery follows.
