# Consolidated platform acceptance · Phases 1–17

**Commercial decision remains HOLD.** Sixteen private development scopes have acceptance records. Phase 9 is open. Phase 0 is the repository foundation. The table summarizes the original decisions. Later work supersedes old “next phase” statements. A recorded result is historical until its relevant suite runs against the candidate.

| Phase record | Accepted development scope | Outside that scope |
| --- | --- | --- |
| [1 · Seller accounts and stores](PHASE_1_ACCEPTANCE.md) | Private setup and scoped membership | Shared identity activation and hardware callbacks |
| [2 · Smart Product Studio](PHASE_2_ACCEPTANCE.md) | Private drafts, recovery and mock recognition | Provider accuracy and physical capture |
| [3 · Photo Studio](PHASE_3_ACCEPTANCE.md) | Private immutable edits and approvals | Device fidelity and release performance |
| [4 · Sourcing and catalog](PHASE_4_ACCEPTANCE.md) | Private pricing, evidence and stock approvals | Authoritative inventory across channels |
| [5 · Marketplace export](PHASE_5_ACCEPTANCE.md) | Reviewed manual packages | Official templates and external delivery |
| [6 · Storefront](PHASE_6_ACCEPTANCE.md) | Private buyer and order rehearsal | Public access, real addresses and fulfilment |
| [7 · Customer mobile](PHASE_7_ACCEPTANCE.md) | Flutter debug shopping and private Seller bridge | Signed client and persistent buyer ownership |
| [8 · Commercial services](PHASE_8_ACCEPTANCE.md) | Simulated payment, settlement and credits | Provider contracts and reconciliation |
| [9 · Commercial release](PHASE_9_ACCEPTANCE.md) | HOLD | All eleven release gates |
| [10 · Standalone Studio](PHASE_10_ACCEPTANCE.md) | Local encrypted project vault | Account binding, sync and recovery policy |
| [11 · Advanced commerce](PHASE_11_ACCEPTANCE.md) | Isolated order books and inventory counts | Durable concurrent reservations |
| [12 · Multi-store checkout](PHASE_12_ACCEPTANCE.md) | Atomic split inside one process | Cross-process consistency and refund recovery |
| [13 · Analytics](PHASE_13_ACCEPTANCE.md) | Seller-scoped simulated metrics | Durable ledger reconciliation |
| [14 · 360 photography](PHASE_14_ACCEPTANCE.md) | Local encrypted frame sequences | Physical camera consistency |
| [15 · 3D reconstruction](PHASE_15_ACCEPTANCE.md) | Synthetic calibrated visual hull | Physical accuracy and unrestricted input |
| [16 · AR](PHASE_16_ACCEPTANCE.md) | Generated video and marker placement | Physical tracking and real-world scale |
| [17 · Virtual try-on](PHASE_17_ACCEPTANCE.md) | Illustrated accessory overlays | Real-user evaluation and physical fit |

Run `node scripts/platform/inventory.mjs` from the repository root. The local report binds each phase record to its content digest and the current Git revision, flags worktree edits and enumerates the commercial blockers. This checks coverage only. No signature, production acceptance or permission to publish is implied.

## Reproduction

Run `./scripts/test-platform-acceptance.ps1` on Windows from a trusted checkout with restored .NET, Flutter and Node dependencies, installed Chromium and free simulator port 4180. The command serializes builds. It stops on a failing suite. A successful run includes an **expected HOLD**. The inventory describes source coverage and never substitutes for test results. Capture the console summary and record skipped tests separately. Keep raw diagnostics private.

Adding `-JointRehearsal` starts local Docker development services and uses a [dedicated Android emulator](modules/customer-seller-integration.md) with a temporary Customer installation and disposable identities. Requires configured ignored local development settings, current Seller production build, cached live build assets, Chrome and free bridge ports. Check the package and ADB mappings before and after. Keep existing development services and unrelated forwards intact. Default runs exclude this step. Neither mode includes physical devices or the full opt-in security suite.

## Consolidated local results

Application baseline `d49d363`. The default runner was exercised after inventory commit `6fb7ac2` with the runner itself under review. The run used cached dependencies and the original application sources. These results are not a signed release manifest.

| Local check | Passed | Skipped or excluded |
| --- | ---: | --- |
| Phase inventory | 2 | No runtime acceptance inferred |
| Flutter Seller | 49 | 1 skipped |
| Flutter Customer | 12 | No hardware |
| .NET Release | 729 | 514 opt-in tests skipped |
| Seller web | 124 | No real provider accuracy |
| Standalone Studio | 13 | Generated frames, camera and portraits |
| Commerce browser | 1 | Simulator only |
| Release policy | 34 | Commercial decision HOLD |

Both Flutter analyzers, Seller web type checks and EF migration drift checks passed. Default regression does not establish that the earlier live security failure is resolved. Joint browser evidence is tracked separately.

## Integration review

The [cross-phase gap review](PLATFORM_INTEGRATION_GAPS.md) maps each phase to connected behavior, a production gap and a verification task. Four inventory and coverage tests passed. The Customer account profile, debug shopping bridge and commercial simulator remain distinct.

## Joint emulator result and production decision

The separate linked run passed one test in 6m57s. It rebuilt the live .NET artifacts and reused the local Seller web build with current browser test scripts. The generated Customer signed in on Android emulator 5554, ordered a private item and checked the same order after Seller fulfilment. The Seller browser recorded a mock payment, packed, shipped and delivered. Customer verified tracking and two remaining units. The run also checked Seller login, private media and dashboard regressions.

The fixture removed owned storage, temporary installation, provider container and reverse mappings. One residual Flutter debug forward was verified against the new VM port and removed. The original 13 forwards remained. This is fresh evidence for the targeted browser path only. No broader live security pass is claimed.

Follow the [production readiness plan](PRODUCTION_READINESS.md). Candidate scope, accountable roles, signatures and all eleven commercial requirements remain open. No approval or release state changed.
