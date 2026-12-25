# ADR 0017: Isolated seller verification administration

Design baseline documented 2026-12-14 following the owner's request for the recommended reviewable design slice. Runtime implementation and real administrator activation are not approved by this ADR.

## Context

Seller setup now has real-backend Android/iOS native evidence. Phase 1 still lacks verification decision workflows. `SellerProfile` has four persisted states and begins PendingVerification; existing account/store routes do not grant verification power. The disabled admin realm has no app clients and only an OTP enrollment required action, which is not executed MFA assurance evidence.

## Decision

Use a separately authenticated administrator issuer, a dedicated future API audience/client and a confidential web BFF. Do not widen the public JWT scheme, create public business records at admin sign-in, use master-admin credentials for business decisions or infer privileges from public Seller roles. Require both validated MFA/freshness and current database grants on every decision.

Document the state machine, operation/revision concurrency, atomic append-only decision audit, minimal read surfaces and explicit conflict declarations in the [verification administration contract](../../security/seller-verification-administration.md). Distinct realm keys alone cannot prevent one human approving their own public seller. Require reviewed administrator-to-public-account conflict links/declarations and deny incomplete coverage; never correlate by email or silently merge identities. Undeclared aliases remain an operational limitation.

Require a disposable real-provider browser gate before relying on ACR/authentication-time mappings. OTP enrollment, password-only SSO and requested assurance are insufficient. Keep the real admin realm/client disabled throughout domain, persistence and disposable identity validation. Follow the [acceptance matrix](../../testing/seller-verification-administration.md) and record deterministic, provider, database and browser evidence separately.

The owner request authorizes this design and test-plan documentation. It introduces no approval/suspension endpoints, migrations, accounts, grants, verification state changes, live evidence collection or publication. Proposed command surfaces and initial session limits are reviewable contracts for later slices, not shipped behavior.

## Consequences

This preserves issuer+subject identity and existing seller ownership while giving privileged review a distinct trust boundary. A modular platform may host an explicit admin authentication scheme later; separate routing is not security by itself. Current public clients, API audiences and secrets remain unchanged.

A real workflow needs additive audit/revision/grant/conflict persistence, a business review checklist, browser MFA assurance proof, controlled enrollment/recovery and retention/operations decisions. Until those gates are implemented and approved, Phase 1 remains open and no administrator client is enabled. Next implement only the pure decision policy/contracts and deterministic tests under a separately requested slice.
