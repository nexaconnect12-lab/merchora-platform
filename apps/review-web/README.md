# Merchora Review v2

Decision BFF intents are now separately gated under [ADR 0039](../../docs/architecture/decisions/0039-isolated-v2-decision-bff-intents.md) and its [runbook](../../docs/deployment/isolated-v2-decision-bff.md). Explicit known-completion selection, immutable encrypted preview/confirmation and original-operation recovery use the existing isolated decision API.

Separate generated-only Review BFF and UI with an independent read-only mode. Default disabled. It has its own `__Host-merchora-review-v2*` cookies, key, encrypted SQLite file and purpose-bound session envelopes. Only the low-level [session store](../../packages/web-session/session-store.ts) is shared; legacy Admin/Seller configuration and command workflows are not imported.

```powershell
npm --prefix apps/review-web ci --ignore-scripts --no-fund --audit=false
npm --prefix apps/review-web run check
npm --prefix apps/review-web test
npm --prefix apps/review-web run build
node apps/seller-web/tests/run-review-v2-network.mjs --bff
node apps/seller-web/tests/run-review-v2-network.mjs --completions
node apps/seller-web/tests/run-review-v2-network.mjs --decision-bff
```

These commands provision genuine owned Keycloak/MFA/TLS/Kestrel/YARP/PostgreSQL fixtures with independent SELECT-only readers and narrow optional writers, and inject generated server-only configuration. It never uses shared `.env` files or activates actual clients/reviewers. Build the .NET solution and install the existing Seller test Chromium dependency first. See [ADR 0036](../../docs/architecture/decisions/0036-isolated-v2-review-bff.md) and the [runbook](../../docs/deployment/isolated-v2-review-bff.md).

`REVIEW_WEB_ISOLATED_TESTING=1` requires a generated `REVIEW_FIXTURE_ID`, exact localhost HTTPS web/API/issuer origins, fixed `fixture-review-web-v2` client, generated secret/key and an absolute private `review-v2-sessions.sqlite` path. The parent directory must exist, be private and have no symlink alias. `REVIEW_WEB_COMMANDS=1` rejects configuration. No business database credentials belong in this process.

Users deliberately sign in with MFA, supply known seller/case/completion/operation references and inspect current context or original receipts. Tokens remain server-held; the browser gets opaque HttpOnly/Secure/SameSite cookies. With both `REVIEW_WEB_COMPLETIONS` and `REVIEW_WEB_DECISIONS` absent/0, only the three known-reference GETs are available. `REVIEW_WEB_COMPLETIONS=1` separately enables synthetic finding selection, encrypted saved intents, preview/explicit confirmation and receipt-first identical retry/conflict recovery. GET/reload never submits. See [ADR 0037](../../docs/architecture/decisions/0037-isolated-v2-completion-intents.md) and its [runbook](../../docs/deployment/isolated-v2-completion-intents.md). `REVIEW_WEB_DECISIONS=1` independently enables decision selection and separate encrypted intents; Approve requires an explicitly opened known completion, and a second unchecked confirmation submits saved facts. Original Decision receipt readback stays distinct from Completion receipts/current eligibility. No queue/latest lookup, lifecycle/security/candidate broker, private evidence content or real verification activation is included. Current API 401/403 removes the review session; dependency/404 failures do not imply noncommit. Explicit logout removes local state before provider I/O.
