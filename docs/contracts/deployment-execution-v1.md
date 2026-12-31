---
id: CONTRACT-DEPLOYMENT-EXECUTION-V1
status: proposed
owner: NukeGeng
last_reviewed: 2026-12-31
---

# Deployment Execution & Controlled Rollback v1 (T13 — Helm / Kubernetes)

> **Trạng thái:** `proposed` — hợp đồng chuẩn đi kèm [ADR-0026](../decisions/0026-helm-kubernetes-sandbox-deployment.md), [FEAT-DEP-001](../features/deployment-management/features/deploy-rollback.md) và [FEAT-DRV-001](../features/deployment-drivers/features/helm-compose-drivers.md). Không có mã nguồn `MOD-DEP` / `MOD-DRV` nào được triển khai cho tới khi chủ dự án duyệt exact-content.

## 1. Phạm vi và nguyên tắc bất biến

Hợp đồng này quy định ranh giới dữ liệu, trạng thái, năng lực driver, quy tắc xác minh độc lập và HTTP API cho lát cắt triển khai đầu tiên của OSS Beta trên **Kubernetes sandbox bằng Helm v3**:

1. **Không có `Verified` nếu thiếu quan sát độc lập:** exit code của Helm hay ACK của worker chỉ là bằng chứng lệnh đã kết thúc, không chứng minh workload đạt trạng thái khỏe đúng digest.
2. **Bất biến tuyệt đối sau khi duyệt:** `ExecutionPlan` gắn cứng `installationId`, `tenantId`, `projectId`, `environmentId`, `targetId`, `namespace`, `releaseId`, `releaseRevision`, `releaseHash`, `artifactDigest` (`sha256`/`sha512`), `chartDigest` (`sha256`), `valuesHash` và `approvalId`. Mọi thay đổi đều phải tạo kế hoạch và phê duyệt mới.
3. **Không tự retry mù khi `Unknown`:** timeout, mất kết nối API server hoặc crash sau khi phát lệnh Helm giữ trạng thái `Unknown` / `Reconciling` cho tới khi có bằng chứng quan sát độc lập.
4. **Rollback là một workflow độc lập có quyền riêng:** yêu cầu `deployment.rollback`, tham chiếu một deployment đã `Verified` trước đó, kiểm tra xung đột trạng thái hiện hành và đi qua lại bước `ObserveVerify`.
5. **Chỉ dành cho sandbox / `Development` / `Test` đã cấp phép rõ ràng:** `LAB-01` mặc định `observe-only`; không tự cấp quyền cho `Staging`/`Production`.

## 2. Quyền hạn và ranh giới Credential (`IAM` + `SEC`)

| Hành động | Permission key bắt buộc | Phạm vi & điều kiện |
|---|---|---|
| Tạo yêu cầu & kế hoạch triển khai | `deployment.request`, `release.read` | Đúng `environmentId` (`Development`/`Test`), `ReleaseRevision` ở trạng thái `frozen`, `ApprovalRequest` ở trạng thái `granted` và còn hạn. |
| Thực thi triển khai | `deployment.execute` | Kèm kiểm tra lại `authority_epoch` và chính sách môi trường ngay trước khi cấp permit thực thi. |
| Xem trạng thái & lịch sử triển khai | `deployment.read` | U/D protected read, giới hạn theo `tenantId`/`environmentId`, `Cache-Control: no-store`. |
| Yêu cầu & thực thi rollback | `deployment.rollback` | Quyền tách biệt với `deployment.execute`; chỉ nhắm tới revision đã `Verified` thuộc cùng `environmentId` & `targetId`. |
| Đối soát trạng thái `Unknown` | `deployment.reconcile` | Chỉ nhận bằng chứng quan sát có kiểm chứng từ backend; không cho gán tay `Verified`. |

**Credential binding (`MOD-SEC`):**
- Thực thi ghi Helm sử dụng consumer riêng `deployment.helm.write.v1` / operation `deployment.execute` (và `deployment.rollback`), **không** dùng lại credential đọc `inventory.readonly.v1` của `T09.1`.
- ServiceAccount / RBAC đích chỉ có quyền tối thiểu trong **đúng 1 namespace sandbox** (`deployments`, `replicasets`, `pods`, `services`, `configmaps`, và Helm release `secrets` có prefix `sh.helm.release.v1.<releaseName>.*`). Cấm `cluster-admin`, cấm `pods/exec`, cấm đọc `Secret` ngoài release của chính ứng dụng.

## 3. Vòng đời trạng thái `Deployment` (`MOD-DEP`)

```text
Planned → PreflightChecked → Executing → Observing → Verified (terminal)
   │             │               │           │
   │             ▼               ▼           ├──► VerificationFailed (terminal)
   │          Blocked         Unknown ◄──────┘
   │             │               │
   ▼             ▼               ▼
Cancelled     Failed        Reconciling ──► Verified / Failed / Unknown
```

Quy tắc chuyển trạng thái bắt buộc:
- `Planned → PreflightChecked`: xác minh đủ permission, approval còn hiệu lực, target active, `DriverCapabilityDescriptor` phù hợp, không có controller GitOps bên ngoài (Argo CD / Flux) đang quản lý workload đích, và không có `DeploymentAttempt` đang `Executing`/`Unknown` trên cùng `(targetId, namespace, releaseName)`.
- `Executing → Observing`: chỉ khi driver trả `DriverExecutionReceipt` có `exitCode == 0` và `observedHelmRevision >= 1`.
- `Executing → Unknown`: mọi timeout (`> 120 s`), đứt kết nối, tiến trình bị kill hoặc kết quả không phân giải được. Không được chuyển thẳng từ `Unknown` sang `Failed` hay tự gọi `Rollback`.
- `Observing → Verified`: chỉ khi bộ xác minh độc lập (`T09.1` Kubernetes read-only observation) thỏa mãn đủ 4 điều kiện trong mục 5 trước `verifyTimeout` (`<= 180 s`).
- `Observing → VerificationFailed`: hết `verifyTimeout` mà pod `ImagePullBackOff` / `CrashLoopBackOff` / `readyReplicas < desiredReplicas` / sai digest, khi đã xác nhận lệnh Helm đã kết thúc sạch (không còn thao tác ghi đang treo).

## 4. Hợp đồng Driver đóng kín (`MOD-DRV` — `helm.kubernetes.v1`)

`IDeploymentDriver` công bố năng lực qua `DriverCapabilityDescriptor`:
- `driverId = "helm.kubernetes.v1"`
- `supportedOperations = ["Plan", "Execute", "Observe", "Rollback"]`
- `supportsDryRun = true`, `supportsAtomicFence = false` *(khai báo trung thực: Helm không cung cấp distributed fencing lock phía server; Kordra dùng single-writer lock + annotation `kordra.io/operation-id` + đối soát `Unknown`)*

### 4.1. Danh sách cờ Helm được phép (Allowlist đóng)

Driver chỉ được dựng danh sách đối số (argument list — **không qua `/bin/sh -c`**) cho 3 lệnh sau:
1. **Dry-run Plan:** `helm upgrade --install <releaseName> <pinnedChartArchivePath> --namespace <namespace> --dry-run=server --atomic=false --no-hooks --values <renderedValuesFile> --set-string image.digest=<pinnedDigest>`
2. **Execute:** `helm upgrade --install <releaseName> <pinnedChartArchivePath> --namespace <namespace> --no-hooks --timeout <budget>s --values <renderedValuesFile> --set-string image.digest=<pinnedDigest>` kèm labels/annotations `kordra.io/deployment-id`, `kordra.io/operation-id`, `kordra.io/plan-hash`
3. **Rollback:** `helm rollback <releaseName> <verifiedHelmRevision> --namespace <namespace> --no-hooks --timeout <budget>s`

**Nghiêm cấm tuyệt đối:** `--post-renderer`, `--enable-dns`, `--insecure-skip-tls-verify`, `--kube-insecure-skip-tls-verify`, `--create-namespace` (namespace phải tồn tại và nằm trong allowlist của target), cho phép Helm hooks trong v1 (`--no-hooks` bắt buộc), hoặc truyền chuỗi cờ tự do từ request/API.

## 5. Quy tắc xác minh độc lập (`ObserveVerify` qua `T09.1`)

Sau khi `Execute` hoặc `Rollback` kết thúc với `exitCode == 0`, `MOD-DEP` gọi kênh đọc **read-only `T09.1`** (`KubernetesWorkloadObservation`, dùng credential `inventory.readonly.v1` độc lập) với khoảng lấy mẫu có giới hạn (`verifyTimeout <= 180 s`). Một bản triển khai chỉ đạt **`Verified`** khi **đồng thời** thỏa mãn cả 4 điều kiện:

1. **Đúng phạm vi:** `targetId` và `namespace` khớp chính xác `ExecutionPlan`.
2. **Thế hệ mới nhất đã áp dụng:** trên các `Deployment` / `StatefulSet` mục tiêu, `status.observedGeneration >= metadata.generation` và không có condition `Progressing=False` (`ProgressDeadlineExceeded`).
3. **Sức khỏe sẵn sàng:** `desiredReplicas > 0`, `updatedReplicas == desiredReplicas`, `readyReplicas == desiredReplicas`, `availableReplicas == desiredReplicas`.
4. **Khớp đúng OCI Digest:** mọi container mục tiêu trong Pod đang `Running`/`Ready` có `imageID` hoặc `image` khớp **chính xác** digest `sha256:...` / `sha512:...` đã pin trong `ExecutionPlan` (hoặc digest của phiên bản đích trong trường hợp `Rollback`). Sai lệch digest lập tức đánh dấu `VerificationFailed` và ghi nhận audit cảnh báo.

## 6. Giao diện HTTP đề xuất (`schemaVersion = 1`)

Tất cả endpoint tuân thủ chuẩn bảo mật hiện có của `Kordra.Api` (session xác thực, `Origin`, `X-Kordra-CSRF`, `Idempotency-Key`, `If-Match` ETag mạnh, `Cache-Control: no-store`, đóng giới hạn body `<= 16 KiB`):

| Method & Path | Mục đích | Mã trả về chính |
|---|---|---|
| `POST /api/v1/environments/{environment}/deployments` | Tạo `ExecutionPlan` bất biến và khởi chạy workflow `helm.sandbox.deploy.v1` từ Release Intent đã duyệt | `202 Accepted` (+ `ETag`), `400`, `401`, `403`, `409`, `422`, `503` |
| `GET /api/v1/deployments/{deployment}` | Đọc trạng thái, timeline `Attempt`, kết quả `ObserveVerify` và liên kết `AuditIntent` | `200 OK`, `401`, `403`, `404`, `503` |
| `POST /api/v1/deployments/{deployment}/rollback` | Tạo workflow rollback mới (`helm.sandbox.rollback.v1`) về một `targetDeploymentId` đã `Verified` | `202 Accepted` (+ `ETag`), `400`, `401`, `403`, `404`, `409`, `412`, `503` |
| `POST /api/v1/deployments/{deployment}/reconcile` | Đối soát trạng thái `Unknown` dựa trên bằng chứng quan sát độc lập từ cluster | `202 Accepted`, `400`, `401`, `403`, `404`, `409`, `412`, `503` |

## 7. Ma trận kiểm thử nghiệm thu bắt buộc (`DEP-E1..E4` & `DRV-C1..C4`)

- **DEP-E1 (Happy path):** `approve → plan → execute → T09.1 observe digest/ready → Verified` với chuỗi audit tương quan từ Release → Approval → Workflow → Deployment.
- **DEP-E2 (Negative security & integrity):** sai tenant (`404`/`403`), thiếu `deployment.execute`/`deployment.rollback` (`403`), approval hết hạn hoặc `executionAuthorized=false` (`403`/`422`), tráo digest/tag (`400`/`409`), xung đột GitOps controller (`409`), bad image (`VerificationFailed`, không bao giờ `Verified`).
- **DEP-E3 (Timeout, Unknown & Rollback conflict):** timeout/mất kết nối khi `Execute` giữ `Unknown` (không tự retry `Execute`, không tự rollback); gửi trùng `Idempotency-Key` trả kết quả gốc; rollback khi đang có thao tác `Unknown` hoặc sai `If-Match` bị từ chối (`409`/`412`).
- **DEP-E4 (Rollback & Sandbox E2E):** triển khai bản v1 `Verified` → triển khai bản v2 bad image (`VerificationFailed`) → kích hoạt rollback có quyền `deployment.rollback` về v1 → `T09.1` xác minh lại đúng digest v1 & `Ready` → `Verified` + audit đầy đủ trên **1 sandbox Kubernetes cô lập cá nhân** (tuyệt đối không chạm `LAB-01`).
- **DRV-C1..C4:** kiểm thử closed argument builder (cấm shell metacharacters, cấm `--post-renderer`, bắt buộc `--no-hooks`), kiểm thử capability mismatch, kiểm thử tách credential `deployment.helm.write.v1` vs `inventory.readonly.v1`.
