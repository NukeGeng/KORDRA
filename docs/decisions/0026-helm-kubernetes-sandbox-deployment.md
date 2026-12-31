---
id: ADR-0026
status: proposed
owner: NukeGeng
last_reviewed: 2026-12-31
---

# ADR-0026 — T13 Sandbox Deployment Execution & Controlled Rollback (Helm / Kubernetes First)

> **Trạng thái:** `proposed` — trình chủ dự án duyệt exact-content (D1–D9) trước khi tạo mã nguồn `MOD-DEP` hoặc `MOD-DRV`. Không thay đổi các ADR đã accepted (`ADR-0005`, `ADR-0015`, `ADR-0016`, `ADR-0021`, `ADR-0022`) và không cấp quyền thao tác cluster hay `LAB-01`.

## 1. Bối cảnh

Sau khi hoàn thiện chuỗi **T01–T12.3f**, KORDRA đã có:
- Quản trị danh tính, tenant, dự án, môi trường, target và chính sách tài nguyên (`T01–T07`).
- Ranh giới credential cô lập (`T08`) và adapter đọc **read-only** Kubernetes (`T09.1`, [ADR-0016](0016-kubernetes-workload-observation.md)) & Nomad (`T09.2`, [ADR-0017](0017-nomad-workload-observation.md)).
- Đăng ký artifact bất biến theo OCI digest (`T10`, [ADR-0018](0018-project-artifact-registration.md)), release intent đóng băng và phê duyệt SoD/TTL (`T11`, [ADR-0005](0005-immutable-release.md), hiện giữ `executionAuthorized=false`).
- Durable workflow engine, internal mTLS permit admission, `Kordra.ControlWorker` độc lập và 5 HTTP workflow routes (`T12.0–T12.3f`, [ADR-0021](0021-durable-workflow-persistence.md), [ADR-0022](0022-controlworker-authority.md)).

Để đạt **Mục 5 của cổng nghiệm thu OSS Beta** ([oss-beta-acceptance.md](../product/oss-beta-acceptance.md)), KORDRA cần triển khai vòng khép kín đầu tiên trên **môi trường sandbox / Development / Test được cấp phép riêng**:
`Approved Release Intent → Execution Plan bất biến → Thực thi có kiểm soát → Xác minh trạng thái độc lập → Audit tương quan & Controlled Rollback`.

## 2. Quyết định đề xuất (D1–D9 — cần chủ dự án chốt)

| # | Chủ đề | Đề xuất cụ thể |
|---|---|---|
| **D1** | Adapter thực thi đầu tiên | Chọn **Helm v3 / Kubernetes** làm adapter đầu tiên cho `T13` (Docker Compose over SSH là bước mở rộng sau dùng chung contract `IDeploymentDriver`). Lý do: tận dụng trực tiếp bộ đọc Kubernetes **read-only `T09.1`** làm kênh xác minh trạng thái độc lập mà không tự tin vào exit code của Helm. |
| **D2** | Ranh giới sở hữu module | `MOD-DEP` (`DeploymentManagement`) sở hữu `Deployment`, `DeploymentAttempt`, `ExecutionPlan`, `RollbackRequest`, `DeploymentOutcome` (schema `dep`) và quyết định `Verified` / `Failed` / `Unknown`. `MOD-DRV` (`DeploymentDrivers`) sở hữu `IDeploymentDriver`, `DriverCapabilityDescriptor`, bộ tạo kế hoạch & thực thi Helm đóng kín. `MOD-WFL` điều phối các bước bền vững qua template bất biến mới. `MOD-INV` (`T09.1`) cung cấp kết quả quan sát độc lập. **Không** trộn logic provider vào `MOD-DEP` hay `MOD-WFL`. |
| **D3** | Kế hoạch thực thi bất biến & `executionAuthorized` | Một `ExecutionPlan` (`schemaVersion=1`) chỉ được tạo từ Release Intent đã `frozen` (`MOD-REL`), Artifact đã xác minh digest `sha256`/`sha512` (`MOD-ART`), và Approval `granted` còn hiệu lực (`MOD-APR`). Thêm phạm vi opt-in có kiểm soát cho môi trường `Development`/`Test` sandbox để bật `executionAuthorized=true` theo chính sách môi trường rõ ràng; **không** tự mở cho `Staging`/`Production`. Cấm tráo image tag (`latest`), cấm sửa chart/values sau khi khóa `planHash`. |
| **D4** | Phân quyền & tách biệt credential ghi | Tách cứng quyền `deployment.request`, `deployment.execute` và `deployment.rollback` (theo [permissions.md](../contracts/permissions.md)). Credential thực thi Helm dùng consumer/binding riêng trong `MOD-SEC` (`deployment.helm.write.v1`), **tách biệt hoàn toàn** với credential đọc `T09.1` (`inventory.readonly.v1`) và chỉ được cấp quyền RBAC Kubernetes tối thiểu trong đúng 1 namespace sandbox đã ghim; cấm cấp `cluster-admin` hay raw kubeconfig đa-namespace. |
| **D5** | Kiểm soát an toàn Helm & Single-Writer | Cấm truyền chuỗi CLI tùy ý, cấm `--post-renderer`, cấm arbitrary chart URL không qua chart digest đã pin, cấm Helm hooks tạo `ClusterRole`/`CRD`/đọc `Secret` ngoài allowlist. Bước `Preflight` bắt buộc kiểm tra nhãn/annotation sở hữu controller (từ chối ghi đè nếu tài nguyên đang thuộc Argo CD / Flux theo [ADR-0004](0004-single-writer-reconciliation.md)). |
| **D6** | Provider fencing & xử lý `Unknown` | Khóa DB / `authority_epoch` của T12 **không** tự hủy một tiến trình Helm cũ đang treo mạng. Mọi lệnh Helm chạy với deadline hữu hạn (`<= 120 s`), gắn annotation `kordra.io/operation-id`, `kordra.io/plan-hash`, `kordra.io/deployment-id` vào release metadata. Timeout/mất kết nối trong khi `Execute` chuyển ngay sang trạng thái **`Unknown` / `Reconciling`**; **nghiêm cấm** tự retry `Execute` hay tự rollback khi chưa đối soát trạng thái thực trên cluster. |
| **D7** | Xác minh độc lập (`ObserveVerify`) | Exit code `0` của Helm chỉ chuyển bước sang `Observing`, **không bao giờ** là `Verified`. `MOD-DEP` chỉ ghi `DeploymentOutcome = Verified` khi kênh đọc độc lập `T09.1` xác nhận trong `verifyTimeout <= 180 s`: đúng `targetId` + `namespace`, `observedGeneration >= metadata.generation`, `readyReplicas == desiredReplicas > 0`, và mọi container image đang chạy khớp **chính xác OCI digest (`sha256`/`sha512`)** của Release Intent. |
| **D8** | Controlled Rollback | Rollback là một **operation/workflow mới độc lập** (`helm.sandbox.rollback.v1`) đòi quyền riêng `deployment.rollback`, tham chiếu đúng một `Deployment` đã `Verified` trước đó (pinned digest & Helm revision), kiểm tra lại xung đột trạng thái đích hiện tại trước khi chạy và bắt buộc đi qua lại bước `ObserveVerify` độc lập. Không bao gồm automatic DB schema rollback. |
| **D9** | Lộ trình triển khai 5 lát (`T13.1–T13.5`) | `T13.1` Domain & Contracts (`MOD-DEP`, `MOD-DRV`, pure tests) → `T13.2` Persistence `dep` + AUD + API endpoints → `T13.3` Helm/K8s driver đóng kín + verifier qua `T09.1` (`DRV-C1..C4` synthetic) → `T13.4` Tích hợp `MOD-WFL` (`helm.sandbox.deploy.v1`, `helm.sandbox.rollback.v1`) & `Kordra.ControlWorker` execution seam (riêng biệt credential) → `T13.5` Nghiệm thu E2E trên **1 sandbox Kubernetes cô lập cá nhân** (kind/k3s/lab riêng, deploy + bad image + timeout/Unknown + rollback + audit; **cấm chạm `LAB-01`**). |

## 3. Phương án đã so sánh và loại bỏ

- **Loại bỏ: Chạy shell script / arbitrary `helm upgrade` string từ UI hoặc API.** Rủi ro command injection, tráo chart/tag và vượt quyền namespace.
- **Loại bỏ: Coi `helm upgrade --wait` exit code 0 là `Verified`.** Vi phạm invariant cốt lõi của `MOD-DEP` (`Success means observed verified health, not only worker ACK`) và không chứng minh được image digest thực tế đang chạy trên pod.
- **Loại bỏ: Tự động rollback khi gặp `Unknown` / timeout.** Khi kết quả lệnh trước chưa rõ (có thể đang rollout dở hoặc đã commit trên API server), tự rollback mù có thể gây đua ghi và làm hỏng dữ liệu.
- **Loại bỏ: Dùng chung credential đọc `T09.1` để ghi Helm.** Phá vỡ nguyên tắc tối thiểu quyền (`least privilege`) và làm mất khả năng đọc đối chứng độc lập khi credential ghi bị thu hồi.

## 4. Hậu quả và ranh giới an toàn

- **Tách ranh giới Worker:** `Kordra.ControlWorker` của T12 hiện không có quyền đọc credential provider (`ArchitectureTests` cấm `ConnectionManagement`). Khi triển khai `T13.4`, mọi truy cập credential thực thi phải đi qua biên tách biệt rõ ràng (tiến trình executor cô lập hoặc capability-scoped execution runner được duyệt riêng trong `T13.4` + cập nhật `ArchitectureTests`), giữ nguyên nguyên tắc không nạp raw secret vào bộ nhớ chung của Control Plane.
- **An toàn môi trường dùng chung:** `LAB-01` tiếp tục giữ cứng trạng thái **`observe-only`**. Phê duyệt ADR này chỉ phê duyệt thiết kế kiến trúc `T13`, **không** cấp quyền tạo cluster, ghi lên cụm công ty hay phát hành sản phẩm.
- **Hợp đồng đi kèm:** [deployment-execution-v1.md](../contracts/deployment-execution-v1.md), [FEAT-DEP-001](../features/deployment-management/features/deploy-rollback.md), [FEAT-DRV-001](../features/deployment-drivers/features/helm-compose-drivers.md).

## 5. Nội dung đề nghị chủ dự án phê duyệt

Để bắt đầu triển khai `T13.1`, chủ dự án xem xét và xác nhận exact-content cho **ADR-0026 (D1–D9)** cùng hợp đồng **[deployment-execution-v1.md](../contracts/deployment-execution-v1.md)**.
