---
id: DOC-USER-GUIDE
status: proposed
owner: NukeGeng
last_reviewed: 2026-12-25
---

# KORDRA — Tổng quan dự án & Hướng dẫn sử dụng đầy đủ

Tài liệu này là điểm bắt đầu thực tế cho chủ dự án, người vận hành và lập trình viên muốn nhanh chóng nắm lại toàn bộ **KORDRA**: dự án giải quyết bài toán gì, hiện tại đã làm xong những gì (và chưa làm gì), cách chạy thử giao diện lẫn backend cục bộ, tra cứu toàn bộ CLI & 29 HTTP `/api/` endpoints (+ `/health/live`), cách thực nghiệm an toàn với lab cá nhân vs cụm công ty (`LAB-01`), và lộ trình để đi tới vận hành thật.

> [!NOTE]
> Tài liệu này là **hướng dẫn tổng hợp (orientation & operator guide)**, không thay thế các tài liệu nguồn sự thật (`GOAL.md`, `AGENTS.md`, `ADR`, `contracts/*`, `features/*/features/*.md`). Trạng thái từng tính năng trong tài liệu này phản ánh đúng mã nguồn đã xác minh tính tới `2026-12-25` (`main@75f5cf1`, PR #38 + bản vá kiểm thử/bảo mật tại PR #40).

---

## Mục lục

1. [Phần 1: KORDRA là gì & Kiến trúc tổng thể](#phần-1-kordra-là-gì--kiến-trúc-tổng-thể)
2. [Phần 2: Bức tranh hiện trạng dự án (`2026-12-25`)](#phần-2-bức-tranh-hiện-trạng-dự-án-2026-12-25)
3. [Phần 3: Hướng dẫn sử dụng theo 4 mức độ](#phần-3-hướng-dẫn-sử-dụng-theo-4-mức-độ)
4. [Phần 4: Hướng dẫn cho Developer & Bảo trì repository](#phần-4-hướng-dẫn-cho-developer--bảo-trì-repository)
5. [Phần 5: Lộ trình các bước tiếp theo để dùng thật](#phần-5-lộ-trình-các-bước-tiếp-theo-để-dùng-thật)

---

## Phần 1: KORDRA là gì & Kiến trúc tổng thể

### 1.1. Mục tiêu và ranh giới sản phẩm

**KORDRA** là một **DevOps Control Plane** tập trung vào lớp điều phối, quản trị quyền và truy vết triển khai trên nhiều loại hạ tầng sẵn có:

- **Những gì KORDRA làm:**
  - Quản lý danh tính cục bộ, tổ chức/tenant, dự án, môi trường và mục tiêu hạ tầng (`IAM`, `TEN`, `PRJ`, `INV`).
  - Phân quyền mịn theo **permission key + resource scope + policy** (`deny-by-default`), tách biệt hoàn toàn giữa `platform` và `tenant`.
  - Cô lập ranh giới credential và đọc trạng thái **read-only** từ hạ tầng thật (`Kubernetes`, `Nomad`, private OCI/Docker registry) mà không lộ secret ra HTTP/log/database.
  - Chuẩn hóa chuỗi phát hành bất biến: **Đăng ký Artifact theo digest (`sha256`/`sha512`) → Tạo & đóng băng Release Intent → Phê duyệt theo chính sách SoD/TTL → Điều phối bền vững (Durable Workflow) → Audit bất biến**.
- **Những gì KORDRA KHÔNG làm:**
  - **Không thay thế** Kubernetes Control Plane, Nomad, Terraform, Helm, Jenkins/GitLab CI/GitHub Actions, Argo CD hay Prometheus/Grafana. KORDRA đứng ở tầng kiểm soát & điều phối phía trên các công cụ đó.
  - **Không thay thế** quy trình phê duyệt sản xuất của con người: hiện tại mọi release intent đóng băng đều có `executionAuthorized = false` cho tới khi hoàn thiện lớp thực thi có kiểm soát (`T12.3d–T13`).

Xem thêm tầm nhìn gốc tại [GOAL.md](../GOAL.md) và bối cảnh kiến trúc tại [bounded-contexts.md](architecture/bounded-contexts.md).

### 1.2. Kiến trúc tổng thể (Modular Monolith + Submodule Frontend)

```text
┌─────────────────────────────────────────────────────────────────────────┐
│  Giao diện người dùng (Git submodule độc lập: clients/)                 │
│  • clients/desktop : Vue 3 + TypeScript + Tauri 2 (preview :1420 / app) │
│  • clients/web     : Đặt chỗ cho web app độc lập                        │
│  • clients/website : Đặt chỗ cho trang giới thiệu                       │
└───────────────────────────────┬─────────────────────────────────────────┘
                                │ (Hiện tại preview offline; tương lai: HTTPS localhost:5128/app/)
                                ▼
┌─────────────────────────────────────────────────────────────────────────┐
│  Kordra.Api (.NET 10, Loopback HTTPS localhost:5128 / Bootstrap :5127)  │
│  • Auth/Session/CSRF (Cookie + X-Kordra-CSRF + Origin guard)            │
│  • Catalog & Resource Policy v1 (TEN, PRJ, INV)                         │
│  • Read-only Workload Adapters (Kubernetes T09.1, Nomad T09.2)          │
│  • Artifact Registry Verifier (T10) & Release/Approval Lifecycle (T11)  │
│  • Offline Admin CLI (identity, policy, credential, approval, recovery) │
└───────┬──────────────────────────┬──────────────────────────┬───────────┘
        │                          │                          │
        ▼                          ▼                          ▼
┌───────────────────┐   ┌───────────────────────┐   ┌─────────────────────┐
│ PostgreSQL 15     │   │ macOS Keychain Child  │   │ Kordra.DbMigrator   │
│ DB: kordra        │   │ (--internal-keychain- │   │ Offline DDL cho 9   │
│ • kordra_admin    │   │  read, stdin/stdout   │   │ module (API phải    │
│   (offline DDL)   │   │  riêng, không lộ key) │   │ dừng & giữ lock)    │
│ • kordra_app      │   └───────────────────────┘   └─────────────────────┘
│   (runtime DML)   │
└───────┬───────────┘
        │  [Đang khóa Inactive: T12.0–T12.3c]
        ▼
┌─────────────────────────────────────────────────────────────────────────┐
│  Messaging (Wolverine + PG) & WorkflowOrchestration (rev 1–7 + Fence)   │
│  → Sẽ nối với Kordra.ControlWorker (T12.3d–f, T12.4) & Drivers (T13)    │
└─────────────────────────────────────────────────────────────────────────┘
```

Sáu **Bounded Context** cốt lõi (xem [bounded-contexts.md](architecture/bounded-contexts.md)):
1. **Identity, Tenancy & Access:** `MOD-IAM`, `MOD-TEN`, `MOD-PAD` (đặt chỗ).
2. **Application & Release Governance:** `MOD-PRJ`, `MOD-ART`, `MOD-REL`, `MOD-APR`, `MOD-CI` (đặt chỗ).
3. **Infrastructure & Execution Control:** `MOD-INV`, `MOD-SEC`, `MOD-DEP` (đặt chỗ), `MOD-DRV` (đặt chỗ), `MOD-AGT` (đặt chỗ).
4. **Durable Orchestration & Messaging:** `MOD-MSG`, `MOD-WFL`, `MOD-SCH` (đặt chỗ).
5. **Audit, Compliance & Reconciliation:** `MOD-AUD`, `MOD-OBS` (đặt chỗ), `MOD-REC` (đặt chỗ).
6. **Notifications & Operator Experience:** `MOD-NOT` (đặt chỗ), `clients/desktop` (submodule).

### 1.3. 5 nguyên tắc an toàn bất biến

1. **Deny-by-default & Không hard-code role:** Không bao giờ phân quyền theo chuỗi `role == "Admin"`. Mọi quyền đi qua permission key, resource scope, policy đã áp dụng và tách biệt `platform` vs `tenant` ([security-multitenancy.md](architecture/security-multitenancy.md), [permissions.md](contracts/permissions.md)).
2. **Bất biến sau khi phê duyệt:** Artifact phải xác minh theo OCI digest (`sha256` hoặc `sha512`); release intent sau khi `freeze` không thể sửa nội dung, tránh tráo image tag ngầm ([ADR-0005](decisions/0005-immutable-release.md), [ADR-0018](decisions/0018-project-artifact-registration.md)).
3. **Thứ tự kiểm tra U/C/D & Authority Fence:** Mọi thao tác đọc nhạy cảm hoặc tiêu thụ credential phải kiểm tra lại quyền qua 3 bước **Use → Credential Consumption → Disclosure**; mọi writer thay đổi quyền hạn đi qua `AuthorityWriterRegistry` và global fence (`12.3c`).
4. **Quyền giữ khóa đơn (Single-writer installation lock):** `Kordra.Api --profile local-pilot`, `Kordra.DbMigrator` và các lệnh CLI offline dùng chung file khóa `process.lock` tại thư mục cài đặt cục bộ — không thể chạy migration hay sửa policy offline khi API đang chạy.
5. **Môi trường dùng chung (`LAB-01`) mặc định `observe-only`:** Không tạo/sửa/xóa resource, không tiêu thụ/xóa 13 business queue, không đẩy thông tin nội bộ/secret/kubeconfig vào repo ([safety-and-change-control.md](reference-environments/lab-01/experiments/safety-and-change-control.md)).

---

## Phần 2: Bức tranh hiện trạng dự án (`2026-12-25`)

Repository hiện có **44 project .NET 10** trong [Kordra.slnx](../Kordra.slnx) (`29 src/` + `15 tests/`), **25 ADR** ([decisions/README.md](decisions/README.md)), **6 file OpenAPI** và submodule frontend `clients/`.

### 2.1. Tiến độ theo từng mốc (`T01–T13`)

| Mốc | Nội dung chính | Trạng thái | Ghi chú thực tế |
| --- | --- | --- | --- |
| **T00** | Bootstrap API loopback (`:5127`) & folder framework | **Đã triển khai** | [ADR-0010](decisions/0010-local-readonly-bootstrap.md); chỉ trả `/health/live`, chặn `403` trên `/inventory`. |
| **T01–T04** | Local PG15 roles, `IAM` local account/session/CSRF, `AUD` immutable audit, `TEN` & `PRJ` persistence | **Đã triển khai** | [ADR-0011](decisions/0011-local-postgresql-roles.md), [ADR-0012](decisions/0012-operator-pilot-runtime-foundation.md); đăng nhập HTTPS cookie + `X-Kordra-CSRF`. |
| **T05–T07** | Resource Policy v1 offline manifest/apply, target metadata `GET /api/v1/targets/{id}`, `POST /api/v2/projects/{id}/environments` | **Đã triển khai** | [ADR-0014](decisions/0014-resource-policy-v1.md); có CLI `policy inspect/apply` và kiểm tra quyền thời điểm gọi. |
| **T08** | Credential boundary (`MOD-SEC`), offline `credential` & `registry-credential`, macOS Keychain child process | **Đã triển khai** | [ADR-0015](decisions/0015-credential-boundary-preparation.md); không mở HTTP endpoint quản lý secret. |
| **T09.1** | Đọc workload **read-only** từ **Kubernetes** (`GET /api/v1/targets/{id}/workloads`) | **Đã triển khai** | [ADR-0016](decisions/0016-kubernetes-workload-observation.md); kiểm chứng synthetic, chưa mở cho cluster thật. |
| **T09.2** | Đọc workload **read-only** từ **Nomad** (`GET /api/v1/targets/{id}/nomad-workloads`) | **Đã triển khai** | [ADR-0017](decisions/0017-nomad-workload-observation.md); TLS custom CA + SPKI pin + IP allowlist + kiểm chứng lab cá nhân. |
| **T10** | Đăng ký & tra cứu **Artifact** theo OCI digest từ private registry (`MOD-ART`) | **Đã triển khai** | [ADR-0018](decisions/0018-project-artifact-registration.md); 5 HTTP routes + CLI `artifact-recovery`. |
| **T11** | **Release Intent** bất biến (`MOD-REL`) & **Approval Governance** SoD/TTL (`MOD-APR`) | **Đã triển khai** | [ADR-0005](decisions/0005-immutable-release.md); 14 HTTP routes + CLI `approval-policy`, `release-recovery`, `approval-recovery`; `executionAuthorized=false`. |
| **UI Preview** | Giao diện **KORDRA Desktop** (`clients/desktop`: Vue 3 + Vite + Tauri 2) | **Preview chạy được** | 9 màn hình chạy offline tại `127.0.0.1:1420` (dữ liệu mô phỏng); bản `dist-connected` chờ Product mở static `/app/`. |
| **T12.0–T12.3c** | Messaging (Wolverine + PG), Durable Workflow rev 1–7, IAM workflow authority v2 SQL, 12.3c writer fence coverage | **Code xong, khóa `Inactive`** | [ADR-0019](decisions/0019-durable-transport-workflow-bootstrap.md)–[ADR-0025](decisions/0025-disposable-regression-database-profile.md); mặc định `Inactive`. Activation bị chặn chủ động bởi `AuthorityWriterRegistry.RequireEnforcedCoverage()`. |
| **T12.3d–T12.3f** | Internal mTLS listener/permit RPC, `Kordra.ControlWorker` + CAP01 pilot, two-process + HTTP workflow endpoints | **Chưa triển khai** | Thiết kế đã được chấp thuận cục bộ tại [t12-remaining-design.vi.md](engineering/t12-remaining-design.vi.md). |
| **T12.4** | Independent host cho worker (đóng máy Mac job vẫn sống) | **Chưa triển khai** | Phụ thuộc hoàn thành T12.3f và vận hành ngoài máy Mac. |
| **T13+** | Execution drivers (deploy/rollback thật trên K8s/Nomad/Helm/Compose), Agent, Observability, Reconciliation | **Chưa triển khai** | Hiện mới có các thư mục module đặt chỗ. |

> [!IMPORTANT]
> **Hai điểm chặn (blockers) đang chủ động giữ `T12` ở trạng thái `Inactive`:**
> 1. Bảng ánh xạ writer cho `sec.registry-binding` còn ở trạng thái `[NEEDS-DECISION]` trong [t12-3c-writer-coverage-scope.vi.md](engineering/t12-3c-writer-coverage-scope.vi.md).
> 2. Hạng mục `D6` (`installation.restore`) chưa có implementation path đã xác minh.
> Cho đến khi hai hạng mục này được chốt và `12.3d–12.3f` hoàn thành, `ControlWorker` không thể kích hoạt.

### 2.2. Bản đồ 20 module nghiệp vụ

- **11 module đã có mã nguồn & bộ test:**
  1. [MOD-IAM — IdentityAccess](features/identity-access/module.md): tài khoản/phiên cục bộ, CSRF, chính sách mật khẩu, role/resource policy, workflow authority v2 SQL & `IAuthorityFence`.
  2. [MOD-AUD — AuditCompliance](features/audit-compliance/module.md): ghi/tra cứu audit bất biến đồng giao dịch, `app.aud_append_bound_intent` SQL (inactive).
  3. [MOD-TEN — TenantManagement](features/tenant-management/module.md): tổ chức, thành viên, scoped grants, chuỗi provenance.
  4. [MOD-PRJ — ProjectEnvironment](features/project-environment/module.md): dự án, ứng dụng, môi trường v2, gắn kết chính sách workflow.
  5. [MOD-INV — InfrastructureInventory](features/infrastructure-inventory/module.md): metadata mục tiêu & adapter đọc workload **read-only** cho Kubernetes (`T09.1`) và Nomad (`T09.2`).
  6. [MOD-SEC — ConnectionManagement](features/connection-secrets/module.md): ánh xạ credential & registry-credential offline, tiến trình con đọc macOS Keychain (`--internal-keychain-read`), `CredentialBroker`.
  7. [MOD-ART — ArtifactManagement](features/artifact-management/module.md): miền giá trị OCI digest, bộ xác minh private registry read-only, danh mục artifact theo dự án.
  8. [MOD-REL — ReleaseManagement](features/release-management/module.md): vòng đời release intent (`draft → freeze → retire`), giữ `executionAuthorized=false`.
  9. [MOD-APR — ApprovalGovernance](features/approval-governance/module.md): chính sách phê duyệt SoD/TTL offline & vòng đời yêu cầu duyệt (`request`, `grant`, `reject`, `revoke`).
  10. [MOD-MSG — Messaging](features/messaging/module.md) *(Inactive)*: Wolverine 6.59.0 + PostgreSQL durability kernel, caller-owned envelope stager, receipts & ACL guards.
  11. [MOD-WFL — WorkflowOrchestration](features/workflow-orchestration/module.md) *(Inactive)*: persistence rev 1–7, timer/wake, cancel/reconcile/reauthorize, `wfl.stage_transition` SQL v2.
- **9 module đặt chỗ (chưa triển khai code nghiệp vụ):** `MOD-DEP` (DeploymentManagement), `MOD-DRV` (DeploymentDrivers), `MOD-AGT` (ExecutionAgents), `MOD-OBS` (Observability), `MOD-REC` (Reconciliation), `MOD-CI` (CIIntegrations), `MOD-NOT` (Notifications), `MOD-SCH` (Scheduler), `MOD-PAD` (PlatformAdmin) — cùng các host đặt chỗ `Kordra.ControlWorker`, `Kordra.Agent`, `Kordra.AppHost`. Xem đầy đủ tại [features/README.md](features/README.md).

---

## Phần 3: Hướng dẫn sử dụng theo 4 mức độ

Bạn có thể sử dụng và trải nghiệm KORDRA từ mức đơn giản nhất (0 cấu hình) tới mức vận hành đầy đủ trên máy Mac cục bộ hoặc thực nghiệm với lab cá nhân. **Không cần kết nối hệ thống công ty để học và trải nghiệm.**

### Mức 1 — Chạy giao diện KORDRA Desktop Preview (Offline, 0 cấu hình)

Phù hợp khi bạn muốn xem lại trải nghiệm người dùng, bố cục màn hình và luồng nghiệp vụ mà không cần cài PostgreSQL hay khởi chạy backend.

```bash
# Đảm bảo đã lấy cả submodule clients/
git submodule update --init

# Cài phụ thuộc và chạy Vite dev server
npm --prefix clients/desktop ci
npm --prefix clients/desktop run dev
```

Mở trình duyệt tại **`http://127.0.0.1:1420/`**. Bạn sẽ thấy **9 màn hình chính** với thanh điều hướng bên trái:
- `Overview` — tổng quan môi trường, release, approval và workload gần đây.
- `Infrastructure` — danh sách target Kubernetes/Nomad, trạng thái observe-only và chi tiết workload.
- `Artifacts` — danh mục OCI digest đã xác minh theo dự án.
- `Releases` — vòng đời draft / frozen / retired release intent.
- `Approvals` — hàng đợi phê duyệt theo chính sách SoD/TTL.
- `Deployments` — mô phỏng luồng triển khai (chức năng thực thi backend sẽ thuộc `T13`).
- `Connections` — danh sách liên kết credential và registry (không hiển thị giá trị secret).
- `Audit log` — nhật ký kiểm toán bất biến.
- `Settings` — cấu hình phiên và thông tin kết nối.

**Chạy ứng dụng Desktop gốc bằng Tauri 2 (tùy chọn, yêu cầu Rust toolchain):**

```bash
npm --prefix clients/desktop run tauri:dev
```

> [!NOTE]
> Bản preview dùng hoàn toàn dữ liệu mô phỏng (`clients/desktop/src/fixtures/mockData.ts`) và gắn nhãn rõ trạng thái synthetic. Nút **Product → Open connected client** trên thanh menu Tauri trỏ về `https://localhost:5128/app/`, sẽ hoạt động sau khi Product hoàn thiện route phục vụ static `/app/`.

---

### Mức 2 — Khởi chạy Backend API chế độ Bootstrap an toàn (`127.0.0.1:5127`)

Phù hợp để kiểm tra nhanh .NET 10 runtime, build toàn bộ solution và xác nhận chế độ đóng mặc định theo [ADR-0010](decisions/0010-local-readonly-bootstrap.md).

```bash
# Kiểm tra đúng phiên bản .NET SDK theo global.json
dotnet --info

# Khôi phục gói theo lockfile và build Release
dotnet restore Kordra.slnx --locked-mode
dotnet build Kordra.slnx --configuration Release --no-restore

# Chạy Kordra.Api không có tham số (chế độ bootstrap an toàn)
dotnet run --project src/Host/Kordra.Api/Kordra.Api.csproj --configuration Release --no-build --no-launch-profile
```

Kiểm tra ở terminal khác:

```bash
curl -i http://127.0.0.1:5127/health/live     # 200 OK -> alive
curl -i http://127.0.0.1:5127/inventory       # 403 Forbidden (chặn cứng)
curl -i http://127.0.0.1:5127/api/inventory   # 403 Forbidden (chặn cứng)
```

Chế độ này không đọc cấu hình ngoài, không mở DB, không đọc Keychain và chỉ nhận `GET`.

---

### Mức 3 — Vận hành Local Pilot đầy đủ trên máy Mac (`https://localhost:5128`)

Mức này bật toàn bộ Control Plane cục bộ (`T01–T11`) với PostgreSQL 15 thật, xác thực phiên HTTPS, phân quyền theo resource policy, và (tùy chọn) Artifact / Release / Approval / Kubernetes / Nomad read-only.

#### Bước 3.1: Chuẩn bị PostgreSQL 15 cục bộ

Thực hiện đầy đủ theo runbook [local-postgresql-setup.md](operations/local-postgresql-setup.md) và [ADR-0011](decisions/0011-local-postgresql-roles.md):
- PostgreSQL 15 nghe chỉ trên **`127.0.0.1:5432`**.
- Tạo 2 database tách biệt:
  - `kordra` — database chạy cục bộ với 2 role riêng: `kordra_admin` (chủ schema, **chỉ dùng cho `Kordra.DbMigrator` và CLI quản trị offline**) và `kordra_app` (chỉ có quyền DML tối thiểu cho runtime API).
  - `kordra_test` — database cô lập cho kiểm thử tự động (`kordra_test` role).
- Mật khẩu lưu riêng trong macOS Keychain hoặc file riêng ngoài Git (tuyệt đối không commit connection string/mật khẩu vào repo).

#### Bước 3.2: Bố trí thư mục cài đặt cục bộ (`~/.local/share/Kordra/`)

Khi chạy `--profile local-pilot`, `Kordra.Api` tải cấu hình từ thư mục dữ liệu cục bộ của người dùng hiện tại (`Environment.SpecialFolder.LocalApplicationData`, tức `~/.local/share/Kordra` trên macOS/Linux). Mọi thư mục phải có quyền riêng tư `0700`, mọi file có quyền `0600`, và **không được chứa symlink** trên bất kỳ đoạn đường dẫn nào:

```text
~/.local/share/Kordra/                                  (chmod 0700)
├── installation.id                                     (chmod 0600, chứa 1 UUID chuẩn định dạng D)
└── <installation-id>/                                  (chmod 0700)
    ├── process.lock                                    (tự tạo & giữ khóa độc quyền khi chạy API/CLI/Migrator)
    ├── local-pilot.json                                (chmod 0600, strict JSON — không cho phép field lạ)
    ├── runtime-db.locator                              (chmod 0600, connection string tới 127.0.0.1:5432/kordra bằng kordra_app)
    ├── localhost.crt.pem                               (chmod 0600, chứng chỉ TLS được hệ thống tin cậy theo Basic X.509 cho hostname localhost, EKU ServerAuth)
    ├── localhost.key.pem                               (chmod 0600, private key tương ứng)
    └── password-denylist.txt                           (chmod 0600, danh sách mật khẩu bị cấm khớp SHA-256)
```

> **Lưu ý quan trọng về TLS trên máy mới (fresh installation):** Kordra hiện **chưa hỗ trợ công cụ bootstrap/cài đặt trust chứng chỉ TLS tự động cho máy mới** (thuộc cổng onboarding sau). `LocalPilotHostOptions.ValidateInstalledCertificate` bắt buộc kiểm tra chuỗi tin cậy gốc của hệ điều hành (`X509Chain.Build`, hostname `localhost`, EKU `ServerAuth`): chứng chỉ self-signed chưa được tin cậy hoặc chỉ bật SSL-only trust trên macOS đều bị từ chối `UntrustedRoot` (trên macOS, .NET 10 yêu cầu chứng chỉ được tin cậy theo Basic X.509 policy trong trust store — xem ghi nhận thực nghiệm tại [release-intent-v1.md](operations/release-intent-v1.md)).

Cấu trúc trường của `local-pilot.json` (theo `LocalPilotHostOptions.cs`):

```json
{
  "RuntimeConnectionStringFile": "/Users/<you>/.local/share/Kordra/<id>/runtime-db.locator",
  "TlsCertificatePemFile": "/Users/<you>/.local/share/Kordra/<id>/localhost.crt.pem",
  "TlsPrivateKeyPemFile": "/Users/<you>/.local/share/Kordra/<id>/localhost.key.pem",
  "PasswordDenylistFile": "/Users/<you>/.local/share/Kordra/<id>/password-denylist.txt",
  "PasswordDenylistVersion": "v1",
  "PasswordDenylistProvenance": "local-operator",
  "PasswordDenylistSha256": "<sha256-hex-64-ky-tu>"
}
```

Các trường tùy chọn bổ sung vào `local-pilot.json` khi muốn bật adapter đọc hạ tầng hoặc private registry có xác thực:
- `NomadTrustConfigurationFile` & `NomadTrustConfigurationSha256` — kích hoạt `GET /api/v1/targets/{targetId}/nomad-workloads`.
- `KubernetesTrustConfigurationFile` & `KubernetesTrustConfigurationSha256` — kích hoạt `GET /api/v1/targets/{targetId}/workloads`.
- `CredentialExecutableFile`, `CredentialExecutableSha256`, `CredentialKeychainLocators` — bắt buộc khi bật Nomad, Kubernetes hoặc private OCI registry không dùng `anonymous`.

#### Bước 3.3: Chạy 9 lệnh offline migration bằng `Kordra.DbMigrator`

**Điều kiện bắt buộc:** `Kordra.Api` phải đang **dừng** (để `Kordra.DbMigrator` giữ được `process.lock`), connection string trỏ đúng `127.0.0.1:5432`, database `kordra`, role `kordra_admin`. API **không bao giờ tự chạy DDL khi khởi động**.

Chạy tuần tự theo thứ tự phụ thuộc của 9 module:

| Thứ tự | Lệnh `Kordra.DbMigrator` | Biến môi trường connection string (`kordra_admin`) |
| --- | --- | --- |
| 1 | `identity-access` | `KORDRA_IDENTITYACCESS_MIGRATION_CONNECTION_STRING` |
| 2 | `audit-compliance` | `KORDRA_AUDITCOMPLIANCE_MIGRATION_CONNECTION_STRING` |
| 3 | `tenant-management` | `KORDRA_TENANTMANAGEMENT_MIGRATION_CONNECTION_STRING` |
| 4 | `project-environment` | `KORDRA_PROJECTENVIRONMENT_MIGRATION_CONNECTION_STRING` |
| 5 | `infrastructure-inventory` | `KORDRA_INVENTORY_MIGRATION_CONNECTION_STRING` |
| 6 | `connection-management` | `KORDRA_CREDENTIAL_MIGRATION_CONNECTION_STRING` |
| 7 | `artifact-management` | `KORDRA_ARTIFACT_MIGRATION_CONNECTION_STRING` |
| 8 | `approval-governance` | `KORDRA_APPROVAL_MIGRATION_CONNECTION_STRING` |
| 9 | `release-management` | `KORDRA_RELEASE_MIGRATION_CONNECTION_STRING` |

Ví dụ mẫu chạy từng module (thay biến môi trường từ file/Keychain riêng, không dán mật khẩu trực tiếp vào lịch sử shell):

```bash
dotnet run --project src/Host/Kordra.DbMigrator/Kordra.DbMigrator.csproj --configuration Release --no-build -- identity-access
```

#### Bước 3.4: Quản trị offline qua CLI của `Kordra.Api`

Mọi thao tác cấp phát tài khoản, áp dụng chính sách quyền, đăng ký credential binding, chính sách duyệt và đối soát sự cố đều thực hiện **offline** (API đã dừng, giữ `process.lock`):
- **Nhóm lệnh `identity` (`enroll-user`, `recover-user`, `disable-user`):** thao tác tương tác trực tiếp trên console (nhập mật khẩu ẩn / xác nhận trên terminal, **không** dùng file manifest, không có bước `inspect` hay đối số SHA-256).
- **Các nhóm lệnh dựa trên manifest / recovery plan còn lại (`policy`, `credential`, `registry-credential`, `approval-policy`, `artifact-recovery`, `release-recovery`, `approval-recovery`):** bắt buộc theo mô hình 2 bước **`inspect → duyệt SHA-256 → apply`**.

| Nhóm lệnh | Cú pháp chính xác | Công dụng & Runbook chi tiết |
| --- | --- | --- |
| **Tài khoản cục bộ** | `Kordra.Api identity enroll-user`<br>`Kordra.Api identity recover-user`<br>`Kordra.Api identity disable-user` | Tạo, khôi phục hoặc vô hiệu hóa tài khoản vận hành (nhập mật khẩu ẩn trực tiếp trên console). |
| **Resource Policy v1** | `Kordra.Api policy inspect <manifest> <admin-locator>`<br>`Kordra.Api policy apply <manifest> <admin-locator> <approved-sha256>` | Xem tác động và áp dụng tổ chức, dự án, target và phân quyền tài nguyên ([resource-policy-v1.md](operations/resource-policy-v1.md)). |
| **Credential Binding** | `Kordra.Api credential inspect <manifest> <admin-locator>`<br>`Kordra.Api credential apply <manifest> <admin-locator> <approved-sha256>` | Gắn kết metadata credential cho target hạ tầng, không lưu giá trị secret ([credential-boundary-v1.md](operations/credential-boundary-v1.md)). |
| **Registry Credential** | `Kordra.Api registry-credential inspect <manifest> <admin-locator>`<br>`Kordra.Api registry-credential apply <manifest> <admin-locator> <approved-sha256>` | Gắn kết metadata credential cho private OCI/Docker registry ([artifact-registration-v1.md](operations/artifact-registration-v1.md)). |
| **Approval Policy** | `Kordra.Api approval-policy inspect <manifest> <admin-locator>`<br>`Kordra.Api approval-policy apply <manifest> <admin-locator> <approved-sha256>` | Ban hành chính sách phê duyệt (SoD, số người duyệt, TTL, phân loại môi trường) ([release-approval-policy-v1.md](operations/release-approval-policy-v1.md)). |
| **Đối soát Artifact** | `Kordra.Api artifact-recovery inspect <plan> <admin-locator>`<br>`Kordra.Api artifact-recovery apply <plan> <admin-locator> <approved-sha256>` | Đối soát trạng thái `unknown` khi đăng ký artifact bị gián đoạn ([artifact-registration-v1.md](operations/artifact-registration-v1.md)). |
| **Đối soát Release** | `Kordra.Api release-recovery inspect <plan> <admin-locator>`<br>`Kordra.Api release-recovery apply <plan> <admin-locator> <approved-sha256>` | Đối soát giao dịch release intent bị gián đoạn ([release-intent-v1.md](operations/release-intent-v1.md)). |
| **Đối soát Approval** | `Kordra.Api approval-recovery inspect <plan> <admin-locator>`<br>`Kordra.Api approval-recovery apply <plan> <admin-locator> <approved-sha256>` | Đối soát quyết định phê duyệt bị gián đoạn ([release-approval-v1.md](contracts/release-approval-v1.md)). |

*(Ghi chú: `--internal-keychain-read` là tiến trình con nội bộ chỉ do `CredentialBroker` khởi chạy với stdin/stdout/stderr được chuyển hướng, không chạy thủ công.)*

#### Bước 3.5: Khởi động `Kordra.Api --profile local-pilot` và tra cứu 29 `/api/` endpoints (+ `/health/live`)

Các biến môi trường opt-in trước khi khởi chạy (bỏ qua nếu chỉ cần Auth + Catalog/Policy):
- Bật **Artifact routes**: đặt `KORDRA_ARTIFACT_CONNECTION_STRING` (trỏ `127.0.0.1:5432/kordra`, role `kordra_app`). Để bật đăng ký mới từ private registry, đặt thêm cả cặp `KORDRA_ARTIFACT_REGISTRY_CONFIGURATION_FILE` và `KORDRA_ARTIFACT_REGISTRY_CONFIGURATION_SHA256`.
- Bật **Release & Approval routes** (bắt buộc cung cấp cả cặp): đặt `KORDRA_RELEASE_CONNECTION_STRING` và `KORDRA_APPROVAL_CONNECTION_STRING`.

Khởi chạy:

```bash
dotnet run --project src/Host/Kordra.Api/Kordra.Api.csproj --configuration Release --no-build -- --profile local-pilot
```

Quy tắc gọi API trên `https://localhost:5128`:
- **Đăng nhập lần đầu (`POST /api/v1/auth/login` — khi chưa có phiên):** gọi `GET /api/v1/auth/csrf` trước để nhận token antiforgery pre-auth, sau đó gửi `POST /api/v1/auth/login` kèm header `Origin: https://localhost:5128` và `X-Kordra-CSRF` để nhận cookie phiên.
- **Mọi thao tác ghi cần xác thực (`POST`/`PUT` còn lại):** bắt buộc có đồng thời phiên cookie đã đăng nhập hợp lệ, header `Origin: https://localhost:5128`, và header CSRF **`X-Kordra-CSRF`**.
- Các thao tác ghi nghiệp vụ (`Artifacts`, `Releases`, `Approvals`, `Environment v2`) yêu cầu thêm header **`Idempotency-Key`** (duy nhất cho từng ý định nghiệp vụ) và **`If-Match`** (ETag mạnh) ở các lệnh cập nhật theo hợp đồng OpenAPI.
- Mọi phản hồi nhạy cảm đều trả `Cache-Control: no-store`.

**Bảng tra cứu đầy đủ 30 routes (29 `/api/` endpoints + `/health/live`):**

| Nhóm | Method & Đường dẫn | Điều kiện bật & Tài liệu OpenAPI |
| --- | --- | --- |
| **Health** (1) | `GET /health/live` *(cùng chặn `403` cứng trên `/inventory`, `/api/inventory`)* | Luôn bật. |
| **Auth & Session** (6) | `GET /api/v1/auth/csrf`<br>`POST /api/v1/auth/login`<br>`GET /api/v1/auth/me`<br>`POST /api/v1/auth/logout`<br>`POST /api/v1/auth/logout-all`<br>`POST /api/v1/auth/password` | Luôn bật trong `--profile local-pilot` ([ADR-0012](decisions/0012-operator-pilot-runtime-foundation.md)). |
| **Catalog & Policy** (2) | `GET /api/v1/targets/{target:guid}`<br>`POST /api/v2/projects/{project:guid}/environments` | Luôn bật trong `--profile local-pilot` ([resource-policy-v1.openapi.json](contracts/openapi/resource-policy-v1.openapi.json)). |
| **Workloads Read-Only** (2) | `GET /api/v1/targets/{targetId:guid}/workloads` *(Kubernetes)*<br>`GET /api/v1/targets/{targetId:guid}/nomad-workloads` *(Nomad)* | Tùy chọn qua `KubernetesTrustConfigurationFile` / `NomadTrustConfigurationFile` ([K8s OpenAPI](contracts/openapi/kubernetes-workloads-v1.openapi.json), [Nomad OpenAPI](contracts/openapi/nomad-workloads-v1.openapi.json)). |
| **Artifacts** (5) | `POST /api/v1/projects/{project}/artifacts`<br>`GET /api/v1/projects/{project}/artifacts`<br>`GET /api/v1/projects/{project}/artifacts/{resource}`<br>`GET /api/v1/projects/{project}/artifact-registrations/{resource}`<br>`GET /api/v1/projects/{project}/artifact-registries` | Tùy chọn qua `KORDRA_ARTIFACT_CONNECTION_STRING` ([artifact-registration-v1.openapi.json](contracts/openapi/artifact-registration-v1.openapi.json)). |
| **Release Intent** (8) | `POST /api/v1/projects/{project}/releases`<br>`POST /api/v1/projects/{project}/releases/{resource}/revisions`<br>`PUT /api/v1/projects/{project}/release-revisions/{resource}/draft`<br>`POST /api/v1/projects/{project}/release-revisions/{resource}/freeze`<br>`POST /api/v1/projects/{project}/release-revisions/{resource}/retire`<br>`GET /api/v1/projects/{project}/releases`<br>`GET /api/v1/projects/{project}/releases/{resource}/revisions`<br>`GET /api/v1/projects/{project}/release-revisions/{resource}` | Tùy chọn qua cặp `KORDRA_RELEASE_CONNECTION_STRING` + `KORDRA_APPROVAL_CONNECTION_STRING` ([release-intent-v1.openapi.json](contracts/openapi/release-intent-v1.openapi.json)). |
| **Release Approvals** (6) | `POST /api/v1/environments/{environment}/release-approvals`<br>`POST /api/v1/environments/{environment}/release-approvals/{request}/grant`<br>`POST /api/v1/environments/{environment}/release-approvals/{request}/reject`<br>`POST /api/v1/environments/{environment}/release-approvals/{request}/revoke`<br>`GET /api/v1/environments/{environment}/release-approvals`<br>`GET /api/v1/environments/{environment}/release-approvals/{request}` | Bật đồng thời với cặp Release/Approval ở trên ([release-approval-v1.openapi.json](contracts/openapi/release-approval-v1.openapi.json)). |

---

### Mức 4 — Thực nghiệm hạ tầng thật / Lab cá nhân (Nomad & Kubernetes)

Phân biệt rạch ròi giữa **lab cá nhân cô lập** và **hạ tầng công ty tham chiếu (`LAB-01`)**:

- **Lab cá nhân (khuyến nghị khi thực nghiệm thật):**
  - **Nomad:** Tham chiếu runbook [local-nomad-lab.md](operations/local-nomad-lab.md) và [nomad-workloads-v1.md](operations/nomad-workloads-v1.md). Cấu hình TLS CA riêng, SPKI pin, IP allowlist và ACL token chỉ có quyền đọc (`read-job`) trong macOS Keychain.
  - **Kubernetes:** Tham chiếu [kubernetes-workloads-v1.md](operations/kubernetes-workloads-v1.md). Hiện T09.1 mới được kiểm chứng synthetic; nếu thử nghiệm trên cụm lab cá nhân riêng, dùng ServiceAccount **chỉ đọc** tối thiểu trong namespace thử nghiệm riêng.
- **Môi trường tham chiếu công ty (`LAB-01`):**
  - Đọc bắt buộc [reference-environments/README.md](reference-environments/README.md) và [safety-and-change-control.md](reference-environments/lab-01/experiments/safety-and-change-control.md) trước mọi thao tác.
  - Mặc định **observe-only**: nghiêm cấm tạo/sửa/xóa resource, consume/ACK/purge 13 business queue, publish MQTT thiết bị, reboot Talos, failover CNPG hoặc chạy chaos trên cụm dùng chung.
  - Nghiêm cấm hard-code tên cụm/queue/payload của `LAB-01` vào code generic và nghiêm cấm lưu kubeconfig/IP nội bộ/token/dữ liệu khách hàng trong repo.

---

## Phần 4: Hướng dẫn cho Developer & Bảo trì repository

### 4.1. Luật tách biệt Product và Clients (`ADR-0013`)

Repository gồm 2 kho Git riêng nối bằng Git submodule ([ADR-0013](decisions/0013-clients-git-submodule.md), [clients-development.md](engineering/clients-development.md)):
- **Product (`KORDRA`):** chứa backend `.NET 10`, tài liệu quản trị/kiến trúc, CI và file `.gitmodules` (chỉ pin commit submodule một cách có chủ đích).
- **Clients (`KORDRA/clients`, repo `NukeGeng/KORDRA-Clients`):** sở hữu hoàn toàn mã nguồn `desktop/`, `web/`, `website/`. Phiên làm việc frontend mở trực tiếp thư mục `clients/`; phiên backend không sửa hay reset `clients/`.

```bash
# Clone lần đầu kèm submodule
git clone --recurse-submodules https://github.com/NukeGeng/KORDRA.git
```

### 4.2. Bộ lệnh kiểm tra bắt buộc trước khi mở PR / hoàn tất thay đổi

```bash
# 1. Toàn vẹn tài liệu, đường dẫn source/test, phạm vi LAB-01 và pin submodule
python3 docs/tooling/doccheck.py --strict-sources
python3 docs/tooling/changeguard.py --base origin/main --working-tree
python3 docs/tooling/scopecheck.py
python3 docs/tooling/submodulecheck.py
python3 -m unittest discover -s docs/tooling/tests
python3 -m unittest discover -s tests/Messaging.Tests -p "test_*.py"

# 2. Build sạch & khóa phiên bản gói NuGet
dotnet restore Kordra.slnx --locked-mode
dotnet build Kordra.slnx --configuration Release --no-restore

# 3. Bộ test .NET offline (không cần bật PostgreSQL local)
dotnet test tests/ArtifactManagement.Domain.Tests/ArtifactManagement.Domain.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/ApprovalGovernance.Domain.Tests/ApprovalGovernance.Domain.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/ReleaseManagement.Domain.Tests/ReleaseManagement.Domain.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/WorkflowOrchestration.Tests/WorkflowOrchestration.Tests.csproj --configuration Release --no-build --no-restore
dotnet test tests/InfrastructureInventory.Bootstrap.Tests/InfrastructureInventory.Bootstrap.Tests.csproj --configuration Release --no-build --no-restore

# 4. Cổng AMR tổng hợp (trên PR thêm: --base <verified-base-SHA>)
python3 docs/tooling/amr.py gates
```

Để chạy đầy đủ cả nhóm test Persistence/HTTP/SQL với PostgreSQL 15 cục bộ (`kordra_test`), tham khảo cấu hình biến môi trường kiểm thử trong `.github/workflows/product-ci.yml` và [local-postgresql-setup.md](operations/local-postgresql-setup.md).

### 4.3. Quy trình thay đổi chuẩn & Điều phối AI (AMR v4)

- Mọi thay đổi mã nguồn phải gắn với `feature_id`, module owner, hợp đồng và negative tests (sai tenant, thiếu quyền, approval hết hạn, duplicate message, crash giữa chừng, outcome `unknown`), đồng thời cập nhật docs + [traceability.md](engineering/traceability.md) + [change-history.md](engineering/change-history.md) trong cùng PR (xem [AGENTS.md](../AGENTS.md) và [WORKFLOW.md](../WORKFLOW.md)).
- Quy trình điều phối AI (AMR v4 — Sol thiết kế có giới hạn, Luna phát triển & chạy cổng xác định, Codex Auto PR Review tối đa 3 vòng trên PR) được quy định tại [engineering/ai-orchestration/README.md](engineering/ai-orchestration/README.md).

---

## Phần 5: Lộ trình các bước tiếp theo để dùng thật

Để chuyển từ **Local Pilot read-only + quản trị phát hành (`T01–T11`)** sang **vận hành triển khai thực tế có kiểm soát**, thứ tự các cổng cần đi qua ([roadmap.md](product/roadmap.md), [t12-remaining-design.vi.md](engineering/t12-remaining-design.vi.md)):

1. **Chốt 2 blocker của 12.3c:** quyết định ánh xạ writer cho `sec.registry-binding` và đường dẫn triển khai `D6` (`installation.restore`), gỡ chặn `AuthorityWriterRegistry.RequireEnforcedCoverage()`.
2. **T12.3d — Internal mTLS Listener & Permit RPC:** thiết lập kênh xác thực hai chiều nội bộ giữa API và Worker (không dùng cookie trình duyệt).
3. **T12.3e — `Kordra.ControlWorker` + CAP01 Pilot:** đưa worker vào chạy thực trên fixture cô lập theo runbook [workflow-worker-pilot.md](operations/workflow-worker-pilot.md).
4. **T12.3f — Two-Process Runtime & HTTP Workflow Endpoints:** mở API điều phối workflow hai tiến trình (API + Worker).
5. **T12.4 — Independent Host cho Worker:** tách `ControlWorker` ra máy chủ/container độc lập ngoài máy Mac cá nhân để job không chết khi gập máy ([operator-workstation.md](product/operator-workstation.md)).
6. **Phục vụ UI `/app/` trên `Kordra.Api`:** ghim bản build `dist-connected` của `clients/desktop` lên `https://localhost:5128/app/` để giao diện kết nối trực tiếp vào API thật.
7. **T13 — Execution Drivers (Deploy / Rollback thật):** tích hợp driver triển khai có kiểm soát cho Kubernetes/Nomad/Helm/Compose sau khi lớp workflow & approval đã được xác minh end-to-end.
8. **Chuẩn bị OSS Beta:** chọn `LICENSE`, kiểm tra [oss-beta-acceptance.md](product/oss-beta-acceptance.md) và rà soát lại [architecture-drift.md](engineering/architecture-drift.md) cùng [technical-debt.md](engineering/technical-debt.md).

---

## Tra cứu nhanh các tài liệu gốc

- **Tầm nhìn & luật vận hành:** [README.md](../README.md) · [GOAL.md](../GOAL.md) · [AGENTS.md](../AGENTS.md) · [WORKFLOW.md](../WORKFLOW.md)
- **Mục lục toàn bộ tài liệu:** [docs/README.md](README.md) · [Operations & Runbooks](operations/README.md) · [Architecture](architecture/README.md) · [ADRs](decisions/README.md)
- **Hợp đồng & OpenAPI:** [Contracts Index](contracts/README.md) · [Permissions](contracts/permissions.md)
- **Theo dõi nợ kỹ thuật & lệch kiến trúc:** [Architecture Drift](engineering/architecture-drift.md) · [Technical Debt](engineering/technical-debt.md) · [Traceability](engineering/traceability.md) · [Change History](engineering/change-history.md)
