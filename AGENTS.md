# Merchora implementation instructions

Read docs/PROJECT_AGREEMENT.md, docs/DEVELOPMENT_ROADMAP.md and docs/IMPLEMENTATION_STATUS.md before changes. The master agreement, including subsequent owner amendments, supersedes earlier proposals. Phase 0 is complete. The owner authorized the next Phase 1 slice: idempotent shared user-profile provisioning keyed by issuer and subject. Keep this task within that slice; do not automatically proceed to onboarding or later phases. Preserve existing work. Never merge to main, force-push, or use destructive Git operations without separate owner authorization.

Consult relevant role instructions in `.openai/agents/` before implementation. These are reusable instructions, not automatically activated agents. Do not spawn independent agents unless requested by the owner.

For each task: review requirements and architecture; implement the smallest appropriate scope; run relevant builds and tests; review authorization, tenant/store isolation and secret handling; update affected documentation and implementation status; record limitations and the next recommended task. Never claim unexecuted checks passed.

## Deliver each implementation slice

The owner grants standing authorization to commit and push each completed implementation slice to the configured GitHub origin on the current approved feature branch. Do this after the slice's relevant checks pass and documentation is updated; do not ask again for routine commits or normal pushes. A slice may complete while the broader phase remains open; explicitly record environment-blocked checks and never describe partial validation as full phase completion.

Review the diff and staged files for secrets and unrelated user changes. Stage only the slice's intended code, tests, configuration and documentation. Use one coherent commit per slice with a clear, scoped message describing the result, such as `feat(studio): protect confirmed draft facts` or `docs(workflow): require commit and push after each slice`. Push normally to the matching feature branch and verify the remote branch points to the local commit. Do not create empty commits, include credentials/generated build output, push directly to main, or merge automatically. If checks fail, fix them before delivery; if authentication, permissions, network access or divergent history blocks delivery, preserve the local work and report the exact blocker without force-pushing or rewriting history. Report the commit, branch and push outcome at the end of the task.

Keep Studio independent of catalog publication. Never silently replace user-confirmed facts. No paid AI, live payments, billing, marketplace APIs, public deployment, 3D or AR without the required owner approval. Use deterministic mocks. Never log tokens, passwords or private seller information. Identity keys are issuer plus subject, never email. Signing into Seller grants no business permission.
