# Admin S5 owned informed consent

Use the [provider prerequisites](genuine-source-provider-acquisition.md) from the repository root. Run the following commands serially.

```sh
dotnet build Merchora.slnx -c Release -m:1
node --test apps/seller-web/tests/source-provider-contract.test.mjs
node apps/seller-web/tests/run-source-provider-network.mjs --consent
```

The last command provisions a disposable PostgreSQL database, four generated Keycloak realms, isolated loopback HTTPS services and Chromium. Require nine passing phases, a successful process exit and the cleanup marker. The existing `--cutover` scenario remains a separate regression. Never supply real credentials or point the driver at shared services.

## What the test establishes

1. Genuine password, TOTP and PKCE sign-in establishes distinct candidate and operator contexts. The runner verifies provider tokens and provisions opaque Secure, HttpOnly, SameSite Strict cookies in those same browser contexts. This handoff belongs to the harness. No production callback or BFF is registered.
2. The operator explicitly selects the sole generated candidate. The [private fixture](../../tests/Merchora.Tests/Live/SourceInformedConsentFixture.cs) loads the prepared challenge and obtains a signed identity from the pinned mTLS source. The versioned policy explains the workspace, purpose, allowed actions, right to decline or withdraw, and audit retention. The candidate can decline and independently choose to review again.
3. Deliberate confirmation binds the exact policy, identity digest, prepared request and candidate session. The consent source denies acquisition before confirmation. The operator must separately confirm admission. No GET submits a command.
4. The [browser-facing process](../../apps/seller-web/tests/source-consent-host.mjs) persists an authenticated AES-GCM journal in the private owned directory before dispatch. On the first admission, the harness drops the response after the service commits. The process restarts on the original port. A deliberate recovery uses the same request and requires an exact replay. Counts include two fixture bootstrap admissions plus the selected candidate.
5. Withdrawal allows preview and cancellation. A forced audit error rolls back the confirmed command. A restart with the wrong key must fail without changing the journal. A valid restart restores the pending command without sending it. The candidate retries the exact original bytes. The gate checks one withdrawal, a withdrawn consent guard, blocked recovery manifest, current admission denial and absence of any further form after restart.

The runner, generated sources, authenticated sessions and database survive browser-host restarts. The ephemeral journal key and withdrawal fingerprint live only in the runner. Full-stack outage, durable production custody, external effects and real human identity approval are outside this gate. Managed scopes remain off. S6 operational acceptance requires separate authorization.
