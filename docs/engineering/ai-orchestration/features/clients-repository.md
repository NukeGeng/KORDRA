---
id: FEAT-CLIENTS-001
feature_id: FEAT-CLIENTS-001
module_id: ENG-TOOLING
status: implemented
owner: engineering-maintainers
phase: Foundation
last_reviewed: 2026-12-25
source_paths: [".gitmodules", "clients", "docs/tooling/submodulecheck.py", "docs/tooling/doccheck.py", "docs/tooling/amr.py", "docs/tooling/changeguard.py", ".github/workflows/docs-ci.yml"]
test_paths: ["docs/tooling/tests/test_submodule_boundary.py"]
---

# FEAT-CLIENTS-001 — Independent frontend repository in clients

## User story / outcome

The maintainer wants two independent development sessions with backend in KORDRA and frontend in the same root's `clients/`, backed by separate Git repositories. Engineering maintainers own this development topology, not a new product bounded context. [ADR-0013](../../../decisions/0013-clients-git-submodule.md) records the owner's explicit narrow approval.

## Pre-conditions

Product base is merged PR #7 at `63a7951f48b4441e880defaf315c3755ff79842b`. The tracked Clients tree contains four reserved READMEs and no application source. No Product or Website feature execution is resumed by this setup.

## Main flow

Extract clients-only history, publish the independent Clients repository, and register its reviewed bootstrap commit as a Product gitlink. Product and Clients have separate branches, indices, PRs, CI and working instructions. Product owns integration-pin updates after a Clients revision is available remotely. See the [operating guide](../../clients-development.md).

## Authorization / tenant-scope review

Actor: repository owner/developer. Scope: repository development setup only. Permission: the owner's explicit setup request; GitHub permissions remain account-managed. Tenant scope: not applicable; no business data, API authorization or infrastructure operation. Preserve AMR v4 role boundaries and human merge authority.

## Negative & recovery scenarios

Reject malformed/extra submodule paths and URLs, non-gitlink entries, unresolved index conflicts, missing or incorrect checked-out pins and dirty CI checkouts. Product must still detect invalid documentation outside Clients, including a similarly named nested folder. Independent frontend edits/commits do not change Product content identity until its staged pin changes. Parent source and .gitmodules edits still invalidate context. Standalone frontend links must not escape into a parent checkout. Preserve source history and local work during recovery; do not reset an active Clients session.

## Acceptance criteria

- The actual working path is `KORDRA/clients` and its `.git` file resolves to separate submodule metadata.
- Existing folder content and clients-only history are retained; no unrelated Product history is published in Clients.
- A standalone Clients clone validates without a Product checkout or provider credentials.
- A fresh recursive Product clone obtains the pinned Clients SHA and passes pin validation.
- Product checks work with an uninitialized submodule and do not consume independently edited frontend files.
- Each repository has deterministic CI and explicit ownership. Connector/Auto Review configuration is reported from observed evidence, never inferred from creating a repo.
- Product gates and meaningful boundary regressions pass. No UI/runtime or proposed ADR acceptance is inferred.

## Source & test traceability

The source/test paths above own the Git topology, deterministic boundary checks, Product discovery and context changes, co-owned with FEAT-AMR-001 where applicable. Clients owns its standalone checker/tests at its pinned commit. Original Product tree history remains in Git and an extraction receipt is retained privately. Validation results are recorded in the operating guide and change history after execution.

Shared-tooling reconciliation, 2026-10-21: the pending `docs/tooling/amr.py` changes implement FEAT-AMR-001's owner-declared output paths and opt-in deterministic gate-evidence reuse. This document records that co-owned file's impact; the indexed Clients gitlink, traversal exclusion and independent working-tree boundary retain their existing semantics. The maintainer authorized this traceability-only update alongside T03 validation. Product's pin check and the existing submodule-boundary regressions verify this boundary without building, testing or modifying Clients/Website.

Clients bootstrap commit: `387c56edc75df8332775e267e8cac50462b781dd`; its [repository-integrity CI](https://github.com/NukeGeng/KORDRA-Clients/actions/runs/39262407727) passed. Only the Git topology/scaffold is implemented. Product integration remains a feature-branch change pending CI/review and human merge; this status does not claim the setup has shipped on Product main or that a frontend application exists.

### Executed setup evidence — 2026-10-20

Full local Product gates passed: 168 tooling tests, 48 Artifact and 85 Inventory Bootstrap tests, scope 39/39, locked restore/zero-warning Release build, docs and nine-path ownership checks. Fresh recursive/standalone/uninitialized public HTTPS clone scenarios passed; the standalone client clone ran its six scaffold tests. The [operating guide](../../clients-development.md#setup-evidence) records exact pins and limitations. Native Clients Auto Review configuration is observed (enabled, PR-open trigger, exhaustive off); no test-only frontend review was triggered, so provider execution awaits a real Clients feature PR. Product integration and human merge remain separate.

## T04 co-owned gate entry point — 2026-10-22

The Product-only solution test command in amr.py now uses MSBuild -m:1 to serialize PostgreSQL test projects whose AUD saturation fixtures intentionally lock a shared table. Clients gitlink/pin handling, metadata-only checks, exclusion rules and independent frontend working tree are unchanged. No Clients source/test/dependency or Website process was accessed. This shared-entrypoint acknowledgment does not resume frontend work or change orchestration/model routing.

## Shared gate budget compatibility — 2026-10-24

T08 increases only the serial Product test stage timeout in docs/tooling/amr.py to 300 seconds, with a deterministic regression. Clients pin validation and exclusion of recursive frontend scans/tests remain unchanged; all other check timeouts remain 90 seconds. This co-owner acknowledgment covers the shared Product tool only and performs no Clients worktree or configuration change.


### Shared gate runner timeout option — 2026-10-30

The co-owned amr.py gate runner adds an explicit bounded product-test timeout (default 300 seconds; permitted 1..1800), with timeout still failing. Clients pin checking, frontend isolation, provider settings and submodule ownership are unchanged; this option does not recursively test Clients.

### Local `.claude` exclusion regression — 2026-12-25

`doccheck.py` and `amr.py` now exclude local `.claude/` worktrees without relaxing `.gitmodules` boundary enforcement; `test_submodule_boundary.py` adds a regression confirming `.claude/worktrees/` is ignored while unregistered submodules still trigger detection when `.gitmodules` is absent. Clients pin and frontend ownership are unchanged.
