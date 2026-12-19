# Complete isolated Admin command-browser gate

Scope: [ADR 0027](../architecture/decisions/0027-real-admin-command-browser.md). Requires the pinned .NET/Node/Playwright/Chromium, Docker and OpenSSL prerequisites of the existing [MFA gate](administrator-mfa-gate.md). No shared services, clients, secrets or real reviewer/decision data are used.

Build before starting live fixtures on Windows; run browser modes sequentially against the production Next build:

```powershell
dotnet build Merchora.slnx -c Release -m:1 -p:MSBuildEnableWorkloadResolver=false
npm --prefix apps/admin-web run check
npm --prefix apps/admin-web test
npm --prefix apps/admin-web run build
npm --prefix apps/seller-web test
node apps/seller-web/tests/run-admin-mfa.mjs --bff --postgres --commands
```

Expect ten `ADMIN_COMMAND_BROWSER_PASS` phases, a ten-pass summary, successful exit and owned-resource cleanup. The command option requires both BFF and PostgreSQL options. CI runs this separately after the preserved read gates. Real limiter window waits are reported; do not raise limits to shorten the run. No hosted result follows from local execution.

1. Real browser password/TOTP MFA and independent actual JWT role/profile checks; actual three-role PostgreSQL host, no decisions.
2. Hidden founder/submitter/related/ineligible contexts; explicit preparation without writes; cross-Origin/forged-CSRF denial without session loss.
3. Concurrent same-intent confirmation commits once; all five transition edges; reopening invalidates approval review readiness.
4. Drop the actual successful committed response at the owned TLS edge; reload stays nondispatching; explicit receipt lookup recovers the original operation.
5. Refuse forwarding before commit; missing receipt stays uncertain; explicit same-binding retry commits once.
6. Two real different HTTP operations at one revision have one winner/one 409; a prepared browser draft remains stale without automatic rebase or write.
7. Hold an actual successful response after commit, terminate the owned Next process, restart with the same key/database and explicitly recover the receipt without another decision.
8. Current DB read-only grant permits original exact replay, rejects new decisions; committed read revocation clears the BFF session and cannot execute a prepared draft.
9. Genuine second reviewer MFA/read-only roles reject commands and foreign receipts. Genuine public-realm browser/PKCE tokens and a forged signature reject Admin commands; Admin tokens reject Seller routes directly and through YARP.
10. Provider logout/fresh reviewer MFA and explicit known-reference lookup display original revision separately from current state; no confirmation surface, private browser storage, bearer exposure or narrow-layout overflow; final provider/local logout.

Exactly **nine** generated ledger events are expected: five transitions on one seller, three on another and one competing-operation winner on a third. Four hidden sellers stay unchanged; the complete unrelated business/settings/member/case snapshot remains identical and stores unpublished. Console verification checks each audit chain and actual role boundary after workflow steps. Grant changes are explicit owner-only test controls, never HTTP enrollment/management routes.

The generated `fixture-reader` has only read permission and actual MFA; only the generated command reviewer/client receives the four signed roles. Synthetic review-completion/reason/conflict facts do not validate production business criteria or human enrollment. TLS trust stays process/owned-browser scoped. Request tokens stay server-side except inside the test driver's memory for direct negative protocol assertions. All upstream responses are byte-bounded; child diagnostics are inspected internally and suppressed if private.

Transport faults are injected at the owned API edge after consuming a genuine API 200, or before forwarding. This does not simulate PostgreSQL power loss or loss of SQL COMMIT acknowledgment. Next termination is actual owned process termination; whole-driver hard-kill/orphan recovery, emergency signing-key removal, production logging/load/session/key/backup/retention, shared activation and publication remain open. Preserve the independent eight controlled BFF, eight command API/SQL, eight persistence/SQL, nine MFA/API and fifteen real read-browser regression gates.
