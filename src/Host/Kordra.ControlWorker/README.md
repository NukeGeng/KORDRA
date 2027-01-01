---
id: LAYOUT-SRC-HOST-KORDRA-CONTROLWORKER
status: implemented
owner: NukeGeng
last_reviewed: 2026-12-31
---

# src/Host/Kordra.ControlWorker

Independent ControlWorker executable for **T12.3e** ([ADR-0022](../../../docs/decisions/0022-controlworker-authority.md), [Worker Authority v1](../../../docs/contracts/worker-authority-v1.md), [FEAT-WFL-001](../../../docs/features/workflow-orchestration/features/durable-workflow.md)).

- **Explicit opt-in only:** `--check-manifest <private-manifest>` validates private manifest/credential/schema pins offline; `--run <private-manifest> --enable-pilot-worker` runs the single-active-holder custody loop with `SIGTERM` drain (`<= 10 s`). Running without flags prints usage and exits `2`.
- **Strict isolation:** References only `BuildingBlocks.Security`, `IdentityAccess` (owner function ports only), `AuditCompliance` (bound append port only), `Messaging` (`CAP01` reservation ledger) and `WorkflowOrchestration`. Contains **zero** `Kordra.Api`, `ConnectionManagement`, `InfrastructureInventory`, Keychain or external provider dependencies (enforced by `ArchitectureTests` and `OwnerFunctionPocArtifactTests`).
- **Fail-closed authority:** Requests short-lived permits over internal mTLS (`WorkflowAdmissionClient`) outside any DB transaction; executes fence → `consume_permit` → `wfl.stage_transition` → `aud_append_bound_intent` → `advance_floor` on one `READ COMMITTED` root under a 2 s monotonic budget; latches custody closed permanently on `Unknown` commit. Live PostgreSQL and two-process activation remain separately gated.
