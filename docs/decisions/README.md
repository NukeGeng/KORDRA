---
id: ADR-INDEX
status: proposed
owner: unassigned
last_reviewed: 2026-12-31
---

# Architecture Decision Records (ADRs)

ADR tracks **why** a design was chosen; status initially `proposed`, so not a finalized baseline. Each file owns its status; ADR-0003 is accepted only for its narrow policy baseline, while ADR-0001/0002/0004/0005 remain proposals with alternatives. New decision → copy [`templates/adr.md`](../templates/adr.md); don't overwrite history; use `supersedes` when replacing prior choice.

| ADR | Decision candidate |
|---|---|
| [0001](0001-modular-monolith.md) | Modular Monolith split API/Worker/Agent processes |
| [0002](0002-messaging-durability.md) | Wolverine + PostgreSQL durability first |
| [0003](0003-tenant-authorization.md) | Accepted narrow permission/trusted-scope baseline; no IAM/login/storage runtime adoption |
| [0004](0004-single-writer-reconciliation.md) | Single desired-state writer/controller owner |
| [0005](0005-immutable-release.md) | Accepted exact T11 release-intent/policy/approval decision (2026-10-27); merged PR #21; deployment execution remains separate |
| [0006](0006-driver-capabilities.md) | Adapter capability model |

| [0007](0007-reference-testbed-not-product.md) | Reference environment is a bounded testbed, not product architecture |
| [0008](0008-domain-bootstrap-validation.md) | Accepted scoped .NET/test bootstrap; other architecture and merge approvals remain separate |
| [0009](0009-source-architecture.md) | Proposed Kordra source/solution layout; requires architecture and Agent-boundary review |

| [0010](0010-local-readonly-bootstrap.md) | Accepted scoped Mac-local host/inventory bootstrap; synthetic tests only, denied ingress until identity/provider decisions |
| [0011](0011-local-postgresql-roles.md) | Accepted local-only PostgreSQL database/role layout; does not adopt product persistence or messaging technology |
| [0012](0012-operator-pilot-runtime-foundation.md) | Accepted exact Foundation T01–T07 scope: Identity, EF/Npgsql, owner-specific identity/authority/audit persistence, local sessions and single-process protected admission; no provider, distributed worker or production access |

| [0013](0013-clients-git-submodule.md) | Accepted narrow independent Clients repository/submodule at the original root path; no UI stack or broader ADR-0009 acceptance |
| [0014](0014-resource-policy-v1.md) | Accepted exact T06 resource-policy supplement on 2026-10-22: IAM immutable policy/head, exact PRJ binding, fixed target.read eligibility and U/D compatibility; implementation evidence pending |

| [0015](0015-credential-boundary-preparation.md) | Accepted exact T08 credential boundary, offline SEC metadata and bounded native macOS Keychain child; synthetic fixture separately authorized |
| [0016](0016-kubernetes-workload-observation.md) | Accepted scoped T09.1a–d Kubernetes workload observation design (2026-10-24); live cluster T09.1e remains gated |
| [0017](0017-nomad-workload-observation.md) | Accepted scoped T09.2a–d Nomad workload observation design (2026-10-24); merged PR #18 |
| [0018](0018-project-artifact-registration.md) | Accepted scoped T10.1a–f digest-first project artifact registration (2026-10-25); merged PR #19 |
| [0019](0019-durable-transport-workflow-bootstrap.md) | Accepted scoped T12.0 MSG/EF/PostgreSQL/Wolverine compatibility PoC (2026-10-30) |

## T09.1 Kubernetes workload proposal — preparation before acceptance, 2026-10-24

[ADR-0016](0016-kubernetes-workload-observation.md) remains proposed: workload-first namespace read, exact provider trust/RBAC, bounded transport and explicit T08 managed-header supplement. The owner's sequencing choice is not ADR acceptance or live-target authorization.


Accepted scope update — 2026-10-24: NukeGeng approved exact ADR-0016 and Kubernetes workloads v1 for T09.1a–d, including the post-C managed-header exception, offline private-PKI residual, exact Namespace identity GET and additive config/scope/freshness caps. This supersedes pending-design approval wording in this section only. Runtime implementation and K09-01–12 verification remain pending. T09.1e, existing secrets, real clusters, Helm and OBS runtime remain excluded; historical checkpoints are preserved without replay.

## Nomad provider accepted design — 2026-10-24

[ADR-0017](0017-nomad-workload-observation.md) accepts T09.2a–d Nomad-first implementation after the owner reported a platform change. It preserves accepted ADR-0016 and records Nomad identity, credential-header and personal-loopback differences. NukeGeng separately approved the exact ADR/contract on 2026-10-24; creating the personal lab alone did not confer Product adoption.

## T10 project artifact registration — proposed 2026-10-25

[ADR-0018](0018-project-artifact-registration.md) and [Artifact registration v1](../contracts/artifact-registration-v1.md) propose bounded digest-first registration against a private OCI/Docker Distribution registry. New project permissions, ART EF persistence, typed SEC registry/reference allocation and current transactional U/C/M/D need exact human acceptance before code. Provider preference is recorded; no implementation, credential/registry access, accepted-ADR replacement or T11 release adoption is implied.

## ADR-0018 accepted scope — 2026-10-25

NukeGeng approved exact ADR-0018 and Artifact registration v1 for T10.1a–f. The decision resolves the design gate recorded above; original hashes/bytes and the explicit owner answer are preserved privately. No proposed wider ADR, live provider/secret use, real migration or implementation/merge is automatically accepted.

## T11 exact proposal — 2026-10-27

[ADR-0005](0005-immutable-release.md) and [Release and approval v1](../contracts/release-approval-v1.md) propose FEAT-APR-002 → FEAT-REL-001 → FEAT-APR-001. Main bc91c2a includes merged T10; no T11 source exists. Acceptance must explicitly cover release-intent rather than execution, Development/Test qualification, explicit SoD/TTL/windows, scoped permissions and owner persistence/transaction boundaries. No accepted ADR, infrastructure permission or merge authority changes before that decision.

## T11 exact owner acceptance — 2026-10-27

NukeGeng accepted ADR-0005, Release and approval v1 and FEAT-APR-002/REL-001/APR-001 for T11.0–T11.3. This supersedes pending-approval wording in the earlier T11 proposal, not historical evidence. Exact pre-annotation hashes and private acceptance receipt are recorded in ADR-0005. T11 runtime implementation and validation remain in progress; no deployment, real database/secret/target operation or merge is authorized by this design acceptance. The user explicitly selected gpt-6.1-terra/xhigh for T11; actual turn metadata and native model catalog confirm this profile.


## T12 design entry — 2026-10-30

T11 PR #21 đã merge thành main `69c5d86f3bc85a23636a475a8785543f1641df84`; reviewed/tested PR head `384449c8f07998add18f32078ceaf34e59e8cafc` có ba CI checks đạt và native Codex follow-up không có finding. Đây không phải chứng nhận deployment hoặc production readiness. [Thiết kế T12 tiếng Việt](../engineering/t12-design.vi.md) và [ADR-0019](../decisions/0019-durable-transport-workflow-bootstrap.md) hiện proposed: PoC MSG/EF/PostgreSQL/Wolverine đi trước adoption MSG/WFL/ControlWorker và distributed authority. Chưa triển khai, cài dependency, duyệt ADR hay thay đổi hạ tầng.


## T12.0 scoped approval recorded — 2026-10-30

NukeGeng duyệt ADR-0019 đúng phạm vi compatibility/fault PoC, candidate pins Wolverine 6.59.0, EF/Npgsql hiện có và test-only UUID fixtures trong kordra_test. Exact proposal hashes/approval receipt được lưu riêng; ADR-0019 được accepted cho scope đó, chưa triển khai và chưa có kết quả compatibility. Toàn bộ T12.1–T12.4, distributed authority, runtime ControlWorker và real-host/provider operations vẫn gated. Case runtime least-privilege chưa thể coi đạt bằng database-owner role; không có quyền tạo role bổ sung. Phiên Sol High hiện tại chỉ ghi nhận approval/handoff, không thực thi Developer task.


| [0020](0020-messaging-runtime-adoption.md) | Accepted scoped T12.1a–f MSG runtime kernel/public transaction adapter, schema/ACL, contract/retention and guarded AUD fixture seam (2026-10-30); no activation or operational approval |


ADR-0020 được NukeGeng accepted ngày 2026-10-30 đúng phạm vi runtime kernel T12.1a–f + guarded AUD isolated-test seam. Proposal bytes đã đóng băng trước annotation; không activation hoặc operational approval. Các dòng proposed trước đây giữ như dated proposal history.

| [0021](0021-durable-workflow-persistence.md) | Accepted scoped design T12.2 persisted workflow/CAS/timer/recovery and scoped workflow actions |
| [0022](0022-controlworker-authority.md) | Accepted scoped design T12.3 service identity/current distributed admission/owner SQL ports and independent ControlWorker |
| [0023](0023-workflow-qualification.md) | Accepted scoped design T12.4 fault and independent-host/Mac-close qualification; operation approval remains separate |
| [0024](0024-workflow-action-policy.md) | Accepted scoped T12.2e action-specific workflow resource policy within existing IAM and PRJ ownership (2026-11-07) |

| [0025](0025-disposable-regression-database-profile.md) | Accepted scoped explicit disposable test database profile; existing data/default/runtime targets preserved; separate DB operation approval required |
| [0026](0026-helm-kubernetes-sandbox-deployment.md) | **Proposed** T13 Helm / Kubernetes sandbox deployment, independent `T09.1` verification and controlled rollback (D1–D9; awaits exact-content owner approval before `MOD-DEP`/`MOD-DRV` source) |

ADR-0024 was accepted by NukeGeng on 2026-11-07 for its exact workflow action policy proposal. The proposed label in the original listing records its earlier status.
