# Merchora

**Capture Once. Sell Everywhere.** AI product sourcing, photography and multi-channel commerce for resellers, initially in Singapore.

Phase 0's .NET 10 foundation is complete. Phase 1 includes private store APIs and Seller web/mobile onboarding, unpublished store creation and revision-checked private settings. Complete Android and iOS setup flows pass against real isolated Keycloak/PostgreSQL/API/YARP, including ownership checks, conflict recovery, secure restoration and logout. Read-only native evidence remains separate. Verification administration, physical-device and release gates remain open. Exact evidence and failed attempts are recorded in implementation status. Commercial integrations remain planned work. See the [seller web guide](docs/deployment/seller-web-local.md) and [seller mobile guide](docs/deployment/seller-mobile-local.md).

For [persistent manual testing on Windows](docs/modules/manual-development.md), run `./scripts/start-manual.ps1` from PowerShell 7. It opens two Seller sessions and the Android Customer app against private local data. Use `./scripts/start-manual.ps1 -Accounts` to view your local test credentials.

- [Owner agreement](docs/PROJECT_AGREEMENT.md)
- [Authoritative roadmap](docs/DEVELOPMENT_ROADMAP.md)
- [Implementation status and limitations](docs/IMPLEMENTATION_STATUS.md)
- [Development guide](docs/DEVELOPMENT_GUIDE.md)
- [Architecture](docs/HIGH_LEVEL_ARCHITECTURE.md)
- [Agent instructions](AGENTS.md)

Run `./scripts/verify.ps1` for backend/web checks on Windows with .NET SDK 10.0.400, Node 24.19.0/npm and Docker CLI installed. Mobile has separate pinned Flutter/build/native checks in its guide. See the development guide before starting infrastructure. No paid services are required.
