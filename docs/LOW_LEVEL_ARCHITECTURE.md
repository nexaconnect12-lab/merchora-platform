# Low-level architecture

`Merchora.Domain.ProductDraft` owns scope, status and a case-insensitive fact dictionary. Facts include provenance and evidence. Suggestions cannot replace confirmed facts. Every edit invalidates approval; approval requires a user-confirmed name. There is no catalog publication event or storage adapter yet.

`Merchora.Application` defines identity keys, store permissions, immutable media metadata, recognition/usage results and provider contracts for recognition, OCR, information, reference retrieval, processing and entitlements. Specialized categorization/description/background providers can be split when their first use case exists.

`StoreAuthorization` performs one EF query binding issuer, subject, tenant, store and the requested permission. Unknown enum values, empty identifiers and missing identity deny access. No app client ID or email grants business rights. No authorization decisions are cached.

`UserProfile` is an immutable minimal identity aggregate with domain-validated issuer/subject bounds and UTC creation. `IUserProfiles` separates use cases from persistence; `UserProfiles` implements parameterized insert-on-conflict and persisted-row reads. Profile endpoints and the store probe share a single authenticated-claim boundary that rejects absent/duplicate/oversized identity references. A profile creates no membership or seller entitlement. See ADR 0003 for concurrency and isolation assumptions.

`MockRecognitionProvider` returns an unidentified suggestion, requests more evidence and records zero cost. It never reads files or calls external services. Rate limiting is currently a per-process fixed window for protected API requests; distributed limits, audit event persistence and telemetry export remain open.
