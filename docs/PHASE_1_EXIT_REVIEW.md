# Phase 1 exit review and fixed completion plan

Reviewed: 2026-12-18, against `d6b5421`. Status: owner approved the development-foundation boundary on 2026-12-18. P1-C1 and P1-C2 consolidated Seller acceptance are complete; P1-C3 awaits acceptance of the recorded report. Phase 1 stays open until acceptance and closeout. Identity readiness, Admin completion and device/release gates are separate workstreams; no shared activation follows.

## Finding

The [roadmap](DEVELOPMENT_ROADMAP.md#phase-1--shared-accounts-and-seller-stores) calls Phase 1 **Shared accounts and seller stores**. Its original capability list is shared authentication, profile provisioning, Seller onboarding, tenant/store creation, store membership/authorization, the Seller mobile foundation and a basic dashboard. These capabilities have recorded delivery evidence.

There is no single, previously agreed, measurable Phase 1 exit checklist. The [agreement](PROJECT_AGREEMENT.md#26-definition-of-done) defines done for individual tasks, not a phase. Later roadmap/status entries keep Phase 1 open for verification administration and separately reviewed device/operational gates. Owner amendments authorize each Admin/review/lifecycle slice while expressly excluding real policy, human enrollment, source acquisition and activation. Repeatedly finishing the next isolated slice therefore cannot close those outstanding gates.

The agreement also requires broader identity and store capabilities without assigning each one to a phase. Calling the original Phase 1 list delivered does not establish that all of the master agreement, identity registration/recovery/social login, staff administration or production readiness is complete. The boundary below is a proposed scope decision, not an interpretation that silently drops those requirements.

## Evidence against the original Phase 1 capabilities

“Delivered” means recorded implementation/validation exists. This review did not rerun application, provider, database, hosted native or physical-device tests.

| Capability | Assessment | Recorded evidence and limits |
| --- | --- | --- |
| Shared authentication | Delivered development password/OIDC path | Shared Keycloak issuer, exact clients, signature/audience checks; web server-held sessions; native browser PKCE. [ADRs 0008–0012 and status](IMPLEMENTATION_STATUS.md). This does not prove every identity-provider feature. |
| Shared account profile | Delivered | Explicit idempotent provisioning keyed by issuer+subject; login/GETs create no profile or business. [Profile slice](IMPLEMENTATION_STATUS.md#phase-1-shared-user-profile-slice--2026-12-07). |
| Seller onboarding | Delivered | Explicit submission, PendingVerification, retry/conflict handling and no permissions from sign-in alone. [Onboarding slice](IMPLEMENTATION_STATUS.md#phase-1-seller-onboarding-and-initial-tenant-slice--2026-12-07). |
| Tenant creation | Delivered initial-business scope | Atomic initial tenant/founding Owner creation; retries cannot restore revoked grants. Additional-business creation and ownership transfer remain separate. [Same onboarding evidence](IMPLEMENTATION_STATUS.md#phase-1-seller-onboarding-and-initial-tenant-slice--2026-12-07). |
| Store creation | Delivered unpublished scope | Owned-tenant derivation, unique slug, explicit creation and conflict handling; no publication. [Store slice](IMPLEMENTATION_STATUS.md#phase-1-unpublished-store-creation-and-authorization--2026-12-08). |
| Membership and isolation | Delivered founding-owner authorization | Current tenant/store checks, foreign access and revoked membership denial; staff invitation/management UI and transfer workflows are not delivered. [Store evidence](IMPLEMENTATION_STATUS.md#phase-1-unpublished-store-creation-and-authorization--2026-12-08). |
| Private store settings | Delivered beyond original minimal list | Validated full replacement, exact revisions, private policies only in editor, retained conflicts and deliberate recovery on web/mobile. [Web setup](IMPLEMENTATION_STATUS.md#phase-1-explicit-seller-web-onboardingstore-setup--2026-12-08), [mobile runbook](deployment/seller-mobile-local.md). Branding/contact/media fields are not all implemented. |
| Basic Seller dashboard | Delivered | Private accessible-store list, pagination and counts; no analytics/public storefront claim. [Dashboard evidence](IMPLEMENTATION_STATUS.md#phase-1-private-owner-store-discoverydashboard-apis--2026-12-08). |
| Seller web complete setup | Delivered and historically validated | Actual browser account/business/store/settings, conflicts, privacy, logout and cross-owner checks. [Web setup evidence](IMPLEMENTATION_STATUS.md#phase-1-explicit-seller-web-onboardingstore-setup--2026-12-08). |
| Seller mobile complete setup | Delivered; emulator/simulator evidence | Android and iOS system-browser login, setup, settings conflict, secure restoration/logout and exact real isolated-backend effects. iOS hosted source `081005e`, [recorded setup evidence](IMPLEMENTATION_STATUS.md#native-ios-complete-setup-validation-implementation--2026-12-14). This is not a physical iPhone or signed release pass. |
| Reviewed local development activation | Delivered limited profile | Only reviewed Seller web/mobile development clients; exact loopback HTTPS/callbacks. [Mobile runbook](deployment/seller-mobile-local.md). Owned-device/shared-realm execution and release readiness remain separate. |

## What is still open

| Area | Actual remaining gap | Approved treatment for the development exit |
| --- | --- | --- |
| Consolidated acceptance | Existing evidence spans different commits/platforms; there is no single signed-off Phase 1 report at a chosen source revision | Required finish milestone below. Reuse evidence only where its source and applicability are explicit. |
| Identity registration/email/recovery | Realm template enables registration, email verification and reset, but configuration flags are not executed email-delivery/user-journey proof. Seller web runbook expressly leaves SMTP/registration readiness separate | Explicitly defer to an Identity readiness workstream. Acceptance uses generated existing accounts; do not advertise public self-service readiness. Phase assignment approved by the owner on 2026-12-18. |
| Google and Apple sign-in | Agreement requires them; no completed provider setup/real ceremony evidence was found in the reviewed configuration/runbooks | Explicitly defer with external credentials/provider setup tracked; do not label shared authentication feature-complete for release. Phase assignment approved on 2026-12-18. |
| Physical iPhone/Android and signed builds | Simulator/emulator and unsigned compile evidence does not establish owned physical-device callbacks, claimed links, signing or distribution | Keep an early, separately authorized owned-device test and release checklist. Device/Mac/signing access must be provided before execution. Not a claimed pass. |
| Admin business review | Isolated read/completion/decision BFF and APIs pass generated-stack tests; real criteria/evidence/input supplier, reviewer approval and shared cutover are not delivered | Retain completed work and track real-use completion as an explicit Administration workstream, independently gated. |
| Reviewer lifecycle | Genuine security operator MFA/private API is validated, but candidate proof/source/consent/session acquisition remains fixture-provisioned | Candidate broker, enrolled identity-source admission/consent, bound proof issuance, security BFF and informed confirmation remain open. |
| Invalidation/reconciliation | Database denial/outbox/CAS/fences exist; source all-path invalidation, real provider workers, multi-instance local-session acknowledgment and external quiescence do not | Preserve Pending/Blocked behavior; keep external consumers and actual operational recovery gated. |
| Real operator/production readiness | Named independent humans/scopes, policy/source/consent approval, emergency/last-operator procedure, key/retention/restore/hosting and accountable activation evidence remain unresolved | Owner/operator workstream; no synthetic result can satisfy it. [Delivery gates](deployment/isolated-v2-lifecycle-broker-reconciliation.md). |
| Staff, branding/contact/media and broader platform features | Founding-owner setup is narrower than all store/master-agreement capabilities; customer/Studio clients and public publication are not activated | Explicit backlog entries, with phase assignment approved rather than silently counted complete. Publication stays in the catalog phase; subscriptions/commercial integration retain their existing gates. |

See the [consolidated acceptance report](PHASE_1_ACCEPTANCE.md) for P1-C2 execution. The [VRI](testing/versioned-review-lifecycle-api.md) and [LBI](testing/isolated-v2-lifecycle-broker-reconciliation.md) matrices remain open as full acceptance contracts. Their partial implementation evidence is retained. Moving their completion out of Phase 1, if approved, does not mark any row passed or authorize Admin use.

## Approved fixed Phase 1 exit

**A developer can use the Seller web app and Android/iOS development app with a generated account to explicitly create an account profile, one initial Seller business and owned unpublished stores, edit private settings, recover safely from conflicts, restore/end sessions and see only authorized resources.** Backend identity is issuer+subject; sign-in/GETs remain read-only; revoked membership denies access. The phase is a development foundation, with no real verification approval, public storefront, distribution or production-readiness claim.

The owner explicitly approved this boundary on 2026-12-18 and instructed consolidated Seller acceptance. Preserve all deferred identity/Admin/device/release requirements in the workstreams below; none is marked passed or removed. The separately requested candidate MFA broker belongs to Administration and cannot add a new Phase 1 exit criterion.

## Three milestones, in order

| Milestone | Fixed deliverable | Acceptance / stop condition |
| --- | --- | --- |
| P1-C1 — Approve the boundary — COMPLETE 2026-12-18 | Owner accepts the development exit and the explicit deferred-work table; record the decision in the agreement/roadmap. Required approval is a scope decision, not permission for a routine commit | Owner approval is recorded. Later changes require an explicit checklist/scope decision; no unrelated workstream automatically adds a new exit gate. |
| P1-C2 — Consolidated Seller acceptance — COMPLETE 2026-12-18 | Choose a source revision; run relevant .NET/web/Flutter checks plus the Seller web full setup and Android/iOS full-setup/read-only gates against owned real backend resources. Fix only defects preventing the approved checklist; record source/run/platform and exact effects, privacy, ownership, conflict recovery, restoration/logout and cleanup | Every required result passes at the recorded applicable source. Native runs need hosted macOS/emulator capacity; unavailable, cancelled or skipped execution stays blocked. New product capabilities and new Admin slices cannot be added to this milestone. No fresh identity/business/shared client seeding or release activation. |
| P1-C3 — Close and hand over | Produce one Phase 1 acceptance report mapping every approved criterion to executed evidence; review limitations/deferred owners; get owner acceptance; mark Phase 1 development foundation complete and name the first Phase 2 Product Studio deliverable | No unresolved defect against the approved checklist; no concealed deferral; docs/commit/push complete. All unexecuted device/Admin/operator/release gates stay visibly open in their workstreams. Phase 1 is not production approval. |

No new candidate broker, BFF, provider worker, social integration, store feature or design-only slice is automatically appended to this completion plan. The latest ADR's “next recommended slice” is a candidate for its workstream, not an obligation to extend Phase 1. A necessary new scope item requires an explicit checklist change, impact review and owner decision.

This is a deliverable-based plan, not a calendar promise. P1-C1 depends on the owner scope decision; P1-C2 depends on CI/macOS capacity and defects actually found; P1-C3 depends on acceptance. There is no evidence-based basis for a percentage-complete claim or guaranteed number of days. The already delivered core does not need speculative new architecture before consolidated acceptance.

## If the expanded Admin scope remains a Phase 1 blocker

Do not present three milestones as sufficient. The remaining bounded work packages are: (1) accountable real policy/operator/source/consent decisions and approved scope; (2) authenticated business-input supplier plus candidate/identity-source broker acquisition and all-path invalidation; (3) private security sessions, human-readable confirmation projection and deliberate BFF lifecycle/recovery; (4) scoped real provider and multi-instance session consumers with unknown-delivery/quiescence fences; (5) genuine integrated LBI/VRI acceptance, operational restore/key/retention/emergency/cutover evidence and separately approved activation; (6) the Seller/device acceptance required by the chosen release boundary. These packages include unresolved owner and external-provider dependencies. The next candidate-broker slice alone will not close Phase 1. No implementation or activation of these packages is authorized by this review.

## Review validation

Reviewed the master agreement, roadmap, implementation evidence, identity templates, Seller web/mobile runbooks, risk register and VRI/LBI delivery contracts. Checked document links/anchors, whitespace, intended documentation-only scope and credential patterns. This review changes no runtime, schema, provider/client setting or gate result. Existing test counts remain historical evidence from their recorded implementation slices.
