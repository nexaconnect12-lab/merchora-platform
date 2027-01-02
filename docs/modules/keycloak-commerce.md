# Production Integration · Stage 12

Run `./scripts/test-unified-staging.ps1` from a trusted checkout on Windows with Docker Desktop, the cached [staging dependencies](../../scripts/staging/stack.mjs), restored .NET tools and Seller web Playwright Chromium. This creates a fresh local installation for one run. No shared realm, global CA installation, backup rotation, public DNS or provider credentials are needed.

## What runs

- Caddy exposes one loopback HTTPS port. Chromium uses only the generated ingress certificate's public key pin. Node and the API containers trust the generated private CA for this run. YARP forwards Customer paths to the shopping container and Seller paths to the platform container. Internal HTTP and database traffic stay inside the Docker network. This does not qualify encrypted east-west transport.
- Two instances of the platform API run as separate Docker processes with independent restarts, distinct host bindings and separate Keycloak introspection secrets. Each accepts its assigned JWT purpose. Both use the same non-owner PostgreSQL application role and ledger. The staging owner applies migrations and grants. API containers cannot migrate the database.
- Chromium submits the genuine Keycloak login forms for generated users in separate Seller and Customer realms. The test harness intercepts each native callback, verifies state and exchanges the code with PKCE. Access to discovery, the token endpoint, introspection and application routes uses HTTPS. The driver exercises mobile OAuth clients and API calls. The [Stage 11 app rehearsal](unified-commerce.md) separately covers Flutter and Next.js with generated tokens. Native callback delivery and production web session integration remain open.
- The opt-in online session policy requires Staging, private commerce simulation, a dedicated purpose and a fixed staging issuer. After signature and claims validation it introspects each request without caching a positive result. Inactive sessions, mismatched subjects or token IDs, timeout, provider failure and wrong-purpose tokens fail closed. Other profiles retain their existing authentication behavior.

## Acceptance sequence

1. Onboard the Seller. Create an unpublished store, private draft, approved image, pricing, counted stock and reviewed listing. Bind Customer shopping to that specific Seller, store and buyer.
2. Buy two of three units. Restart the Customer service, replay the original checkout and reserve through Seller. Restart Seller. Require both order histories to show the same accepted ID, exactly one persisted order and one available unit.
3. Deny other Seller and Customer accounts and crossed roles. End each original session at Keycloak. Reject refresh, old-token reads, a Seller cancellation and a Customer retry. Check that Seller logout leaves Customer access intact.
4. Sign in again and reconcile the same persisted order and stock. Verify the original tokens remain denied. Stop Keycloak and require both previously valid sessions to fail. Remove owned containers and network, including the disposable databases.

This exercise covers single-store commerce across process restarts. Provider outage denial is separate from disaster recovery. Signed clients, physical devices, external payments, independent production qualification and owner launch approval remain open.

## Stage 12 · Validate Keycloak session revocation and checkout recovery across HTTPS staging services

The private Docker rehearsal passed genuine Seller and Customer browser PKCE, signed access and refresh denial after logout, unrelated-account isolation, independent API restarts, PostgreSQL order replay and stock reconciliation, fresh login and fail-closed provider outage checks. Owned staging resources were removed. Seven staging tests and six inventory checks passed. Targeted .NET regression passed 45 with one skipped. Native callback delivery, signed app acceptance and production qualification remain separate. Phase 9 launch stays on HOLD pending owner approval.
