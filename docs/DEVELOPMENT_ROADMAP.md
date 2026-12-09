# Authoritative development roadmap

Approved 2026-12-07; scope advanced 2026-12-08. Backend account/store APIs and seller web foundation are complete. The owner authorized explicit web account/seller onboarding, store creation and configuration forms with CSRF/validation/revision conflict handling. Later slices and phases require their own authorization.

## 24. Authoritative implementation roadmap

### Phase 0 — Project foundation

Status: development foundation completed on 2026-12-07. Local validation and hosted Linux CI passed, including 17 deterministic and 8 live security/operations tests at close-out. See [implementation status](IMPLEMENTATION_STATUS.md) for subsequent slice evidence and limitations. Production/browser/MFA release gates remain tracked.

- Repository inspection.
- Consolidated project agreement.
- Architecture documentation.
- Development agents.
- Buildable .NET foundation.
- Initial bounded contexts.
- Keycloak configuration.
- PostgreSQL configuration.
- Docker Compose development infrastructure.
- API gateway foundation.
- Health checks.
- OpenAPI.
- AI provider contracts and mocks.
- Tenant isolation foundation.
- CI pipeline.
- Automated tests.

### Phase 1 — Shared accounts and seller stores

Status: backend account/store APIs, seller web foundation and explicit onboarding/store setup forms are completed. Setup passed 59 deterministic .NET, 12 web security and 15 live tests locally and on hosted Linux CI; evidence is in [implementation status](IMPLEMENTATION_STATUS.md). Phase 1 remains in progress: the read-only Flutter foundation is implemented with native validation/activation gates; mobile setup and verification administration remain. Sign-in/GETs create no business records; explicit commands require protected user submissions. Only the reviewed local seller-web client is enabled, and stores stay unpublished.

- Shared authentication.
- User profile provisioning.
- Seller onboarding.
- Tenant creation.
- Store creation.
- Store membership and authorization.
- Seller mobile application foundation.
- Seller mobile native validation/activation gate: foundation code and automated build/unit coverage are separate from successful Android/iOS system-browser, secure-storage and signed device validation. Keep real mobile disabled while callback/logout evidence is incomplete; see ADR 0010 and implementation status.
- Verified 2026-12-09: hosted Android system-browser PKCE/private discovery/secure restoration/logout and Android/iOS vault runtime checks pass, alongside unsigned iOS compilation. Next gate: the real iOS system-browser/provider flow against trusted HTTPS, followed by reviewed development activation. Physical devices and signed releases remain separate.
- Added the dedicated iOS XCTest/HTTPS/Keycloak gate and executed its local protocol preflight; native hosted execution is pending until observed. The iOS API fixture is synthetic, with backend isolation covered separately. See ADR 0011 and implementation status; real mobile remains disabled.
- Basic seller dashboard.

### Phase 2 — Smart Product Studio

- Camera capture.
- Gallery import.
- Product drafts.
- OCR.
- Barcode scanning.
- AI product recognition.
- Structured product information.
- Verification and editing.
- Persistent Studio Gallery.
- Offline and quick capture workflows.

### Phase 3 — Professional photo studio

- Background removal.
- Product segmentation.
- Product-preserving enhancement.
- Image formatting.
- Media storage.
- Image versioning.
- Photo review and approval.

### Phase 4 — Product sourcing, pricing and catalog

- Source shop information.
- Purchase costs.
- Ready-stock and pre-order configuration.
- Pricing engine.
- Product variants.
- Product catalog.
- Store-specific product publication.

### Phase 5 — Marketplace export

- Manual export packages.
- Marketplace category and attribute mappings.
- TikTok Shop export.
- Shopee export.
- Lazada export.
- Channel-specific image formatting.
- Listing validation.

### Phase 6 — Public storefront and customer orders

- Public customer website.
- Shareable storefront URLs.
- Product browsing.
- Product details.
- Single-store shopping cart.
- Order requests.
- Seller confirmation.
- Ready-stock and pre-order workflows.

### Phase 7 — Dedicated customer mobile application

- Flutter customer application.
- Shared account authentication.
- Store discovery.
- Product search.
- Shopping cart.
- Orders.
- Notifications.
- Customer account management.

### Phase 8 — Commercial integrations

Subject to explicit approval:

- Marketplace API integrations.
- Payment provider integration.
- Seller settlement architecture.
- Inventory synchronization.
- Subscription billing.
- AI credit management.

### Phase 9 — Commercial release

- Physical iPhone testing.
- Android testing.
- TestFlight.
- App Store preparation.
- Google Play preparation.
- Production deployment.
- Security validation.
- Performance validation.
- Seller beta onboarding.
- Customer feedback.
- Commercial launch.

### Phase 10 and later — Future expansion

- Standalone Merchora Studio.
- Advanced commerce.
- Multi-store checkout.
- Advanced analytics.
- 360-degree photography.
- True 3D reconstruction.
- AR.
- Virtual try-on.

The seller Product Studio and marketplace export workflow may be released independently before the full customer marketplace is completed.

Begin physical-device testing as early as possible.
