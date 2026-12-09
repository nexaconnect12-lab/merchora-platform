# Merchora

**Capture Once. Sell Everywhere.** AI product sourcing, photography and multi-channel commerce for resellers, initially in Singapore.

Phase 0's .NET 10 foundation is complete. Phase 1 includes private store APIs and seller web sign-in, explicit onboarding/store creation, protected settings forms and a private dashboard. The separate Flutter Seller mobile foundation adds secure native sessions and read-only store discovery; hosted Android PKCE/logout and Android/iOS secure-storage checks pass. The iOS system-browser gate remains open and the real mobile client stays disabled. Commercial integrations remain planned work. See the [seller web guide](docs/deployment/seller-web-local.md) and [seller mobile guide](docs/deployment/seller-mobile-local.md).

- [Owner agreement](docs/PROJECT_AGREEMENT.md)
- [Authoritative roadmap](docs/DEVELOPMENT_ROADMAP.md)
- [Implementation status and limitations](docs/IMPLEMENTATION_STATUS.md)
- [Development guide](docs/DEVELOPMENT_GUIDE.md)
- [Architecture](docs/HIGH_LEVEL_ARCHITECTURE.md)
- [Agent instructions](AGENTS.md)

Run `./scripts/verify.ps1` for backend/web checks on Windows with .NET SDK 10.0.400, Node 24.19.0/npm and Docker CLI installed. Mobile has separate pinned Flutter/build/native checks in its guide. See the development guide before starting infrastructure. No paid services are required.
