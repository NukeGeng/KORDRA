[![Kordra — DevOps Control Plane](banner.png)](https://kordra.id.vn)

<div align="center">

# Kordra

**Điều phối release. Kiểm soát triển khai. Truy vết mọi thay đổi.**

*One Control Plane. Any Infrastructure.*

[kordra.id.vn](https://kordra.id.vn) · [Hướng dẫn sử dụng](docs/user-guide.md) · [Mục lục tài liệu](docs/README.md) · [Kiến trúc](docs/architecture/README.md) · [Roadmap](docs/product/roadmap.md)

[![Documentation integrity](https://github.com/NukeGeng/KORDRA/actions/workflows/docs-ci.yml/badge.svg?branch=main)](https://github.com/NukeGeng/KORDRA/actions/workflows/docs-ci.yml)
[![Product validation](https://github.com/NukeGeng/KORDRA/actions/workflows/product-ci.yml/badge.svg?branch=main)](https://github.com/NukeGeng/KORDRA/actions/workflows/product-ci.yml)

</div>

Kordra là một **DevOps Control Plane** tập trung quản lý **ý định triển khai (release intent), quyền hạn & phê duyệt (policy/approval), điều phối bền vững (durable workflow), xác minh trạng thái và audit bất biến** trên hạ tầng hiện có (Kubernetes, Nomad, Helm, Docker Compose/SSH, OCI registry và CI). Kordra **không thay thế** Kubernetes Control Plane, Nomad, Jenkins hay Argo CD.

> **Lâu rồi mới quay lại dự án?** Đọc ngay **[Hướng dẫn tổng quan & sử dụng đầy đủ (docs/user-guide.md)](docs/user-guide.md)** để nắm lại toàn bộ kiến trúc, những gì đã chạy được, cách khởi động UI/Backend cục bộ, 29 HTTP `/api/` endpoints (+ `/health/live`), CLI vận hành offline và các mốc tiếp theo.

---

## Trạng thái thực tế của dự án (`2026-12-25`)

Dự án đang ở cuối giai đoạn **Foundation + Operator Pilot Core** (`main@bbb623b`, đã hợp nhất tới PR #40; nhánh tổng hợp hiện tại đưa thêm **T12.3d-2, 12.3c blockers, 12.3e `Kordra.ControlWorker`, 12.3f Workflow HTTP và bản đề xuất `ADR-0026`**). Repository **không còn là bản bootstrap 6 project**, mà hiện gồm **46 project .NET 10** (`30 src/` + `16 tests/`) trong [Kordra.slnx](Kordra.slnx) và ứng dụng **Vue 3 / Tauri 2** độc lập tại submodule `clients/`.

| Mức độ | Phạm vi | Tình trạng thực tế |
| --- | --- | --- |
| **Đã triển khai & chạy cục bộ** | **T01–T11** (`IAM`, `AUD`, `TEN`, `PRJ`, `INV`, `SEC`, `ART`, `REL`, `APR`) | Có persistence PostgreSQL/EF Core 10, 9 lệnh `Kordra.DbMigrator`, `Kordra.Api` (chế độ bootstrap `127.0.0.1:5127` và `--profile local-pilot` HTTPS `localhost:5128`), 29 HTTP `/api/` endpoints (+ `/health/live`), CLI quản trị offline, đọc **read-only** workload từ Kubernetes/Nomad, đăng ký artifact theo digest từ private OCI registry, tạo/đóng băng release intent & quy trình duyệt SoD/TTL (`executionAuthorized=false`). |
| **Đã triển khai giao diện preview** | **`clients/desktop`** (submodule `KORDRA-Clients`) | Giao diện Vue 3 + TypeScript (9 màn hình) chạy offline tại `http://127.0.0.1:1420` bằng dữ liệu mô phỏng, kèm bản build `dist-connected` chờ Product phục vụ static `/app/`. |
| **Đã có code & test nhưng đang khóa `Inactive`** | **T12.0–T12.3c** (`MSG`, `WFL`, `IAM workflow authority v2`, `AuthorityFence`) | Wolverine + PostgreSQL durability kernel, WFL persistence rev 1–7, timers/wakes, operator cancel/reconcile/reauthorize, `SECURITY DEFINER` SQL owner functions và 12.3c writer fence coverage. Mặc định `Inactive`; activation vẫn bị chặn chủ động bởi `AuthorityWriterRegistry.RequireEnforcedCoverage()`. |
| **Chưa triển khai (cổng kế tiếp)** | **12.3d–12.3f**, **T12.4**, **T13**, static `/app/` | Listener mTLS nội bộ + permit RPC (`12.3d`), `Kordra.ControlWorker` độc lập (`12.3e–f`, `T12.4`), driver thực thi deploy/rollback thật (`T13`), và route phục vụ UI `/app/` trên `Kordra.Api`. Chưa phải bản production-ready hay OSS Beta phát hành công khai; repo chưa có `LICENSE`. |

---

## Bắt đầu nhanh (3 phút)

Yêu cầu: Git, Python 3.11+, .NET SDK theo [global.json](global.json) (và Node.js 22 nếu chạy UI trong `clients/desktop`).

### 1. Xem giao diện Kordra Desktop Preview (không cần DB hay cluster)

```bash
git clone --recurse-submodules https://github.com/NukeGeng/KORDRA.git
cd KORDRA

npm --prefix clients/desktop ci
npm --prefix clients/desktop run dev
# Mở trình duyệt tại: http://127.0.0.1:1420/
```

Mọi dữ liệu trong bản preview đều là synthetic fixtures (`src/fixtures/mockData.ts`), không kết nối backend hay hạ tầng thật.

### 2. Build & chạy Backend API (chế độ bootstrap an toàn)

```bash
dotnet restore Kordra.slnx --locked-mode
dotnet build Kordra.slnx --configuration Release --no-restore

dotnet run --project src/Host/Kordra.Api/Kordra.Api.csproj --configuration Release --no-build --no-launch-profile
# Terminal khác:
curl http://127.0.0.1:5127/health/live   # trả về: alive
```

Chế độ mặc định chỉ nghe `127.0.0.1:5127`, trả `alive` tại `/health/live` và từ chối `403` mọi yêu cầu `/inventory` hoặc `/api/inventory`. Để chạy **Local Pilot đầy đủ (`https://localhost:5128`)** với PostgreSQL cục bộ, tài khoản đăng nhập, đọc Kubernetes/Nomad và API artifact/release/approval, xem chi tiết tại **[docs/user-guide.md](docs/user-guide.md#phần-3-hướng-dẫn-sử-dụng-theo-4-mức-độ)**.

### 3. Chạy kiểm tra tài liệu & kiểm thử tự động

```bash
# Kiểm tra toàn vẹn tài liệu, phạm vi LAB-01 và pin submodule
python3 docs/tooling/doccheck.py --strict-sources
python3 docs/tooling/scopecheck.py
python3 docs/tooling/submodulecheck.py
python3 -m unittest discover -s docs/tooling/tests

# Chạy các bộ test .NET offline (Domain, Workflow, Bootstrap/Architecture/SQL/Fence)
dotnet test tests/ArtifactManagement.Domain.Tests/ArtifactManagement.Domain.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/ApprovalGovernance.Domain.Tests/ApprovalGovernance.Domain.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/ReleaseManagement.Domain.Tests/ReleaseManagement.Domain.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/WorkflowOrchestration.Tests/WorkflowOrchestration.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/InfrastructureInventory.Bootstrap.Tests/InfrastructureInventory.Bootstrap.Tests.csproj --configuration Release --no-build --no-restore
```

---

## Kiến trúc & bản đồ repository

```text
KORDRA/
├── src/
│   ├── BuildingBlocks/Security/          # FairAsyncReaderWriterAdmissionGate, capacity guard
│   ├── Host/
│   │   ├── Kordra.Api/                   # Loopback API (bootstrap :5127 + local-pilot :5128) & offline CLI
│   │   ├── Kordra.DbMigrator/            # Offline owner migrations cho 9 module (yêu cầu API đã dừng)
│   │   └── Kordra.ControlWorker/         # Đặt chỗ cho T12.3e–f worker độc lập
│   ├── Modules/
│   │   ├── IdentityAccess/               # Local auth/sessions, roles, resource policies, IAM workflow v2 SQL & fence
│   │   ├── AuditCompliance/              # Enlisted immutable audit append/lookup & bound SQL append
│   │   ├── TenantManagement/             # Organizations, memberships, scoped grants & provenance
│   │   ├── ProjectEnvironment/           # Projects, applications, environments v2 & policy bindings
│   │   ├── InfrastructureInventory/      # Targets, metadata & read-only Kubernetes/Nomad adapters
│   │   ├── ConnectionManagement/         # Credential & registry-credential bindings + macOS Keychain child
│   │   ├── ArtifactManagement/           # OCI digest domain, registry verifier & project artifact catalog
│   │   ├── ReleaseManagement/            # Immutable release intent (draft → freeze → retire)
│   │   ├── ApprovalGovernance/           # Approval policies (SoD/TTL) & grant/reject/revoke lifecycle
│   │   ├── Messaging/                    # Wolverine + PostgreSQL durable kernel & caller-owned stager (inactive)
│   │   ├── WorkflowOrchestration/        # Durable workflow rev 1–7, timers/wakes, owner SQL v2 (inactive)
│   │   └── <9 module khác>/              # Đặt chỗ (Deployment, Drivers, Agents, Obs, Rec, CI, Notif, Sched, Pad)
│   └── Execution/                        # Đặt chỗ cho T13 drivers & protocols
├── tests/                                # 16 test projects (Domain, Persistence, HTTP, Architecture, Fence, WFL, MSG, ControlWorker)
├── clients/                              # Git submodule độc lập (NukeGeng/KORDRA-Clients): desktop/, web/, website/
├── docs/                                 # User guide, specs, ADRs (0001–0026), contracts, OpenAPI, runbooks, tooling
├── .github/workflows/                    # docs-ci.yml (docs + AMR + clients-pin) & product-ci.yml (PG15 + build + tests)
├── Kordra.slnx                           # Root solution (46 projects: 30 src + 16 tests)
├── GOAL.md · AGENTS.md · WORKFLOW.md     # Tầm nhìn, luật vận hành bắt buộc & vòng đời thay đổi
```

---

## Quy tắc an toàn cốt lõi

1. **Không hard-code role:** Mọi quyết định quyền dùng permission key + resource scope + policy hiện hành (deny-by-default), tách biệt `platform` và `tenant`.
2. **Bất biến sau khi duyệt:** Artifact pin bằng OCI digest (`sha256`/`sha512`), release intent đóng băng bất biến; không thay thế tag ngầm.
3. **Thứ tự U/C/D & Authority Fence:** Mọi thao tác đọc nhạy cảm và sử dụng credential kiểm tra lại quyền tại Use → Credential Consumption → Disclosure; các writer thay đổi quyền đi qua writer gate và global fence (`12.3c`).
4. **Môi trường công ty / dùng chung (`LAB-01`) mặc định `observe-only`:** Không tạo/sửa/xóa tài nguyên, không tiêu thụ/xóa business queue, không đưa secret/kubeconfig/dữ liệu khách hàng vào repo. Xem [quy tắc an toàn LAB-01](docs/reference-environments/lab-01/experiments/safety-and-change-control.md).
5. **Tách biệt Product và Clients:** Phiên backend mở root `KORDRA`; phiên frontend mở riêng `KORDRA/clients` ([ADR-0013](docs/decisions/0013-clients-git-submodule.md), [clients-development.md](docs/engineering/clients-development.md)).

---

## Tài liệu tra cứu nhanh

| Bạn muốn tìm | Tài liệu chuẩn |
| --- | --- |
| **Hướng dẫn sử dụng & vận hành từ A–Z** | **[docs/user-guide.md](docs/user-guide.md)** |
| Tổng mục lục toàn bộ tài liệu | [docs/README.md](docs/README.md) |
| Tầm nhìn, luật bắt buộc và quy trình thay đổi | [GOAL.md](GOAL.md) · [AGENTS.md](AGENTS.md) · [WORKFLOW.md](WORKFLOW.md) |
| Tiến độ chi tiết & lộ trình các mốc | [Roadmap](docs/product/roadmap.md) · [Operator Pilot Plan](docs/product/operator-pilot-plan.md) |
| Kiến trúc & danh sách ADR (`0001–0025`) | [Architecture](docs/architecture/README.md) · [ADRs](docs/decisions/README.md) |
| Hợp đồng API, OpenAPI & phân quyền | [Contracts](docs/contracts/README.md) · [Permissions](docs/contracts/permissions.md) |
| Runbook cài đặt PostgreSQL, Nomad/K8s, Recovery | [Operations Index](docs/operations/README.md) |
| Nợ kỹ thuật, lệch kiến trúc & lịch sử thay đổi | [Architecture Drift](docs/engineering/architecture-drift.md) · [Technical Debt](docs/engineering/technical-debt.md) · [Change History](docs/engineering/change-history.md) |

---

<div align="center">

**Kordra** · [kordra.id.vn](https://kordra.id.vn)

</div>
