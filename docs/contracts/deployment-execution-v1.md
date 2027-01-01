---
id: CONTRACT-DEPLOYMENT-EXECUTION-V1
status: proposed
owner: NukeGeng
last_reviewed: 2027-01-01
---

# Deployment Execution & Controlled Rollback v1 (T13 — Helm / Kubernetes)

> **Trạng thái:** `proposed` — hợp đồng chuẩn đi kèm [ADR-0026](../decisions/0026-helm-kubernetes-sandbox-deployment.md), [permissions.md](permissions.md), [FEAT-DEP-001](../features/deployment-management/features/deploy-rollback.md) và [FEAT-DRV-001](../features/deployment-drivers/features/helm-compose-drivers.md). Không có mã nguồn `MOD-DEP`, `MOD-DRV` hay phần mở rộng `T13.0` của `MOD-INV` nào được triển khai cho tới khi chủ dự án duyệt exact-content.

## 1. Phạm vi và nguyên tắc bất biến

Hợp đồng này quy định ranh giới dữ liệu, trạng thái, năng lực driver, quy tắc xác minh độc lập và HTTP API cho lát cắt triển khai đầu tiên của OSS Beta trên **Kubernetes sandbox bằng Helm v3**:

1. **Không có `Verified` nếu thiếu quan sát độc lập đầy đủ:** exit code của Helm hay ACK của worker chỉ là bằng chứng lệnh đã kết thúc; mọi snapshot quan sát bị `partial` hoặc có kind `unavailable` đều không được phép chuyển sang `Verified`.
2. **Tách biệt phê duyệt thực thi T13 khỏi T11:** `ReleaseRevision` (`frozen`) và `ApprovalRequest` (`granted`) của T11 luôn giữ nguyên **`executionAuthorized=false`** theo `ADR-0005` / `release-approval-v1.md`. Quyền thực thi một `ExecutionPlan` chỉ đến từ **`ExecutionApproval`** riêng của T13 gắn chặt `planHash` bất biến, phạm vi `environmentId`/`targetId`/`namespace`, SoD và TTL hữu hạn.
3. **Bất biến tuyệt đối & chỉ hỗ trợ `sha256` trong v1:** `ExecutionPlan` (`schemaVersion=1`) khóa cứng `installationId`, `tenantId`, `projectId`, `environmentId`, `targetId`, `namespace`, `releaseId`, `releaseRevision`, `releaseHash`, `artifactDigest` (**chỉ `sha256:<64-hex>`** khớp năng lực chuẩn hóa của `MOD-INV`; artifact chỉ có `sha512` bị từ chối với `422 unsupported_digest_algorithm`), `chartDigest` (`sha256`), `valuesHash`, `releaseApprovalId` (T11) và `executionApprovalId` (T13). Mọi thay đổi đều phải tạo kế hoạch và `ExecutionApproval` mới.
4. **Re-verify byte thực tế trước khi gọi Helm:** driver không bao giờ thực thi từ đường dẫn mutable không kiểm chứng; chart archive và file values phải được stage bất biến (`0700`/`0400`) và đối chiếu lại SHA-256 đúng bằng `chartDigest` & `valuesHash` ngay trước khi `exec`.
5. **Không tự retry mù hay đánh dấu `Failed` khi Helm thoát khác `0` / `Unknown`:** vì `Execute` không bật `--atomic`, mọi mã thoát khác `0` sau khi đã phát lệnh Helm (cũng như timeout, mất kết nối API server, bị kill hoặc kết quả không phân giải được) đều chuyển sang `Unknown` / `Reconciling` cho tới khi có đối soát trạng thái thực độc lập.
6. **Rollback là một workflow độc lập có quyền và phê duyệt riêng:** yêu cầu `deployment.rollback` cùng `ExecutionApproval` riêng, tham chiếu một deployment đã `Verified` trước đó có `verifiedHelmRevision` vẫn còn được giữ trong lịch sử Helm, kiểm tra xung đột trạng thái hiện hành và đi qua lại bước `ObserveVerify`.
7. **Chỉ dành cho sandbox / `Development` / `Test` đã cấp phép rõ ràng:** `LAB-01` mặc định `observe-only`; không tự cấp quyền cho `Staging`/`Production`.

## 2. Quyền hạn và ranh giới Credential (`IAM` + `SEC`)

Tất cả khóa quyền dưới đây được đăng ký trong đề xuất T13 của [permissions.md](permissions.md) ở phạm vi `environment` (deny-by-default, không cấp mặc định):

| Hành động | Permission key bắt buộc | Phạm vi & điều kiện |
|---|---|---|
| Tạo yêu cầu & kế hoạch triển khai | `deployment.request`, `release.read` | Đúng `environmentId` (`Development`/`Test`), `ReleaseRevision` ở trạng thái `frozen` (chưa `retired`), T11 `ApprovalRequest` ở trạng thái `granted` còn hạn (`executionAuthorized=false` không đổi), artifact có OCI digest `sha256`. |
| Tạo kế hoạch rollback | `deployment.rollback` | Quyền tách biệt với `deployment.request`/`deployment.execute`; chỉ tạo `ExecutionPlan` rollback ở trạng thái `Planned` nhắm tới deployment đã `Verified` cùng `environmentId` & `targetId` có `verifiedHelmRevision` còn tồn tại (chưa tự duyệt hay tự chạy). |
| Phê duyệt kế hoạch thực thi / rollback | `deployment.approve` | Tạo T13 `ExecutionApproval` gắn cứng `ExecutionPlan.planHash`, phạm vi `environmentId`/`targetId`/`namespace`, áp dụng SoD (người duyệt bắt buộc khác người tạo kế hoạch deploy/rollback) và TTL hữu hạn. |
| Thực thi triển khai | `deployment.execute` | Đòi đồng thời: `ReleaseRevision` vẫn `frozen`, T11 `ApprovalRequest` (`releaseApprovalId`) **vẫn `granted`, chưa hết hạn và chưa bị thu hồi**, T13 `ExecutionApproval` đang `granted` còn hạn khớp `planHash`, kiểm tra lại `authority_epoch` và chính sách môi trường ngay trước khi cấp permit thực thi. |
| Thực thi rollback | `deployment.rollback` | Đòi T13 `ExecutionApproval` của rollback plan đang `granted` còn hạn khớp `planHash`, revision đích chưa bị `retired` hoặc pruned, kiểm tra lại `authority_epoch` và chính sách môi trường ngay trước khi cấp permit thực thi rollback. |
| Xem trạng thái & lịch sử triển khai | `deployment.read` | U/D protected read, giới hạn theo `tenantId`/`environmentId`, `Cache-Control: no-store`. |
| Đối soát trạng thái `Unknown` | `deployment.reconcile` | Chỉ nhận bằng chứng quan sát độc lập có kiểm chứng từ backend; cấm gán tay `Verified`. |

**Credential binding & ranh giới Kubernetes RBAC khả thi (`MOD-SEC`):**
- Thực thi ghi Helm sử dụng consumer riêng `deployment.helm.write.v1` / operation `deployment.execute` (và `deployment.rollback`), **không** dùng lại credential đọc `inventory.readonly.v1` của `MOD-INV`.
- **Ranh giới RBAC khả thi (`HELM_DRIVER=configmap`, 0 quyền `secrets`):** Do Kubernetes RBAC không hỗ trợ wildcard trong `resourceNames` và không áp dụng `resourceNames` cho verb `create` trên `secrets`, driver Helm v1 **bắt buộc dùng storage driver `HELM_DRIVER=configmap`** đặt trong **một namespace sandbox cô lập riêng cho từng target/app** (không chia sẻ với ứng dụng khác). ServiceAccount ghi Helm chỉ được cấp `Role` cục bộ trong đúng namespace sandbox đó trên `deployments`, `statefulsets`, `replicasets`, `pods`, `services`, `configmaps` (cho manifest app và metadata release Helm) và có **0 quyền trên `secrets`** (không `get`/`list`/`create`/`update`/`patch`/`delete` trên `secrets`). Helm values cấm chứa raw secret; secret runtime của workload sandbox được quản trị viên cluster cấp phát ngoài luồng. Cấm `cluster-admin`, cấm `pods/exec`, cấm quyền đọc/ghi ở phạm vi cluster.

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
- `Planned → PreflightChecked`: xác minh đủ permission, T11 `ReleaseRevision` vẫn `frozen` (chưa `retired`, digest `sha256`), **T11 `ApprovalRequest` (`releaseApprovalId`) vẫn `granted`, chưa hết hạn và chưa bị thu hồi** (với triển khai mới; với rollback thì `ReleaseRevision` đích chưa bị `retired`), T13 `ExecutionApproval` (`granted`, còn hạn, khớp `planHash`), target active, `DriverCapabilityDescriptor` phù hợp, không có controller GitOps bên ngoài (Argo CD / Flux) đang quản lý workload đích, không có `DeploymentAttempt` đang `Executing`/`Unknown` trên cùng `(targetId, namespace, releaseName)`, và (với rollback) `verifiedHelmRevision` vẫn còn trong lịch sử ConfigMap release. Các điều kiện hiệu lực của T11 `ApprovalRequest` và T13 `ExecutionApproval` cũng được kiểm tra lại dưới authority fence ngay trước khi cấp permit bước `Execute`.
- `PreflightChecked → Blocked` / `Failed`: **chỉ** khi lỗi xảy ra trước khi phát lệnh Helm (chứng minh tuyệt đối 0 hiệu ứng ngoài — ví dụ sai SHA-256 của chart/values tại ranh giới staging, xung đột GitOps, revision rollback đã bị pruned, hoặc hết hạn approval trước khi `exec`).
- `Executing → Observing`: chỉ khi driver trả `DriverExecutionReceipt` có `exitCode == 0` và `observedHelmRevision >= 1`.
- `Executing → Unknown`: **mọi mã thoát khác `0` (`exitCode != 0`) sau khi đã khởi chạy tiến trình Helm** (vì `--atomic=false` có thể đã ghi dở dang một phần Kubernetes object), cũng như mọi timeout (`> 120 s`), đứt kết nối, tiến trình bị kill hoặc kết quả không phân giải được. Không được chuyển thẳng sang `Failed`, không tự retry `Execute` và không tự gọi `Rollback` trước khi hoàn tất đối soát độc lập (`Reconciling`).
- `Observing → Verified`: chỉ khi bộ xác minh độc lập (`MOD-INV` `kubernetes-workloads-v2`) thỏa mãn toàn bộ điều kiện đầy đủ trong mục 5 trước `verifyTimeout` (`<= 180 s`).
- `Observing → VerificationFailed`: hết `verifyTimeout` với bằng chứng quan sát **đầy đủ (`coverage == "complete"`)** cho thấy rollout thất bại (`progressingDeadlineExceeded == true`, pod `ImagePullBackOff`/`CrashLoopBackOff`, `readyReplicas < desiredReplicas`, hoặc sai digest `sha256`), sau khi lệnh Helm đã kết thúc sạch (`exitCode == 0`).
- `Observing → Unknown`: hết `verifyTimeout` nhưng kênh quan sát vẫn chỉ thu được snapshot `partial`, có resource set `unavailable`, hoặc mất liên lạc với cluster (không kết luận bừa `Verified` hay `VerificationFailed`).

## 4. Hợp đồng Driver đóng kín (`MOD-DRV` — `helm.kubernetes.v1`)

`IDeploymentDriver` công bố năng lực qua `DriverCapabilityDescriptor`:
- `driverId = "helm.kubernetes.v1"`
- `supportedOperations = ["Plan", "Execute", "Observe", "Rollback"]`
- `supportedDigestAlgorithms = ["sha256"]`
- `helmStorageDriver = "configmap"`
- `supportsDryRun = true`, `supportsAtomicFence = false` *(khai báo trung thực: Helm không cung cấp distributed fencing lock phía server; Kordra dùng single-writer lock + annotation `kordra.io/operation-id` + đối soát `Unknown`)*

### 4.1. Staging bất biến theo nội dung & Danh sách cờ Helm được phép (Allowlist đóng)

Trước mỗi lệnh `Plan` hoặc `Execute`, driver phải:
1. Tạo thư mục tạm riêng cho operation (`0700`, không đi qua symlink) và ghi chart archive `.tgz` cùng file `values.yaml` đã render thành file thường chỉ-đọc (`0400`, đặt tên theo digest `sha256`).
2. **Đọc và tính lại SHA-256 trên chính byte của hai file đã stage**; đối chiếu khớp tuyệt đối với `ExecutionPlan.chartDigest` và `ExecutionPlan.valuesHash`. Nếu sai lệch hoặc phát hiện symlink/quyền mở rộng → hủy ngay **trước khi `exec` Helm** (0 hiệu ứng ngoài).
3. Chỉ chạy với biến môi trường đóng kín gồm `HELM_DRIVER=configmap` (và không nạp kubeconfig/env môi trường host).

Driver chỉ được dựng danh sách đối số (argument list — **không qua `/bin/sh -c`**) cho 3 lệnh sau:
1. **Dry-run Plan:** `helm upgrade --install <releaseName> <stagedChartTgz> --namespace <namespace> --dry-run=server --atomic=false --no-hooks --values <stagedValuesFile> --set-string image.digest=<pinnedSha256Digest>`
2. **Execute:** `helm upgrade --install <releaseName> <stagedChartTgz> --namespace <namespace> --atomic=false --no-hooks --history-max 50 --timeout <budget>s --values <stagedValuesFile> --set-string image.digest=<pinnedSha256Digest>` kèm labels/annotations `kordra.io/deployment-id`, `kordra.io/operation-id`, `kordra.io/plan-hash`
3. **Rollback:** `helm rollback <releaseName> <verifiedHelmRevision> --namespace <namespace> --no-hooks --timeout <budget>s` *(chỉ chạy sau khi preflight xác nhận `verifiedHelmRevision` vẫn hiện diện trong lịch sử release ConfigMap; nếu không còn → từ chối `409`/`422 revision_pruned` trước khi gọi Helm)*

**Nghiêm cấm tuyệt đối:** `--post-renderer`, `--enable-dns`, `--dependency-update`, `--insecure-skip-tls-verify`, `--kube-insecure-skip-tls-verify`, `--create-namespace` (namespace sandbox phải tồn tại sẵn và nằm trong allowlist của target), cho phép Helm hooks trong v1 (`--no-hooks` bắt buộc), tải chart từ remote URL khi `Execute`, hoặc truyền chuỗi cờ tự do từ request/API.

## 5. Quy tắc xác minh độc lập (`T13.0` INV v2 + `ObserveVerify`)

### 5.1. Tiền đề bắt buộc `T13.0` (`kubernetes-workloads-v2`, sở hữu bởi `MOD-INV`)

Hợp đồng [kubernetes-workloads-v1.md](kubernetes-workloads-v1.md) (`T09.1`) hiện tại chỉ trả `generation`, `observedGeneration`, `desiredReplicas`, `readyReplicas`, `availableReplicas`, `podPhase`, `podReady`, `images[].declaredDigest` (`sha256`), `images[].reportedRuntimeDigest` (`sha256`) và **không** trả `updatedReplicas` hay điều kiện `Progressing=False`, đồng thời cho phép phản hồi `partial` (`> 25` items) hoặc per-kind `unavailable` (`403`).

Do đó, trước khi triển khai `T13.3` `ObserveVerify`, lát `T13.0` bổ sung phần mở rộng additive **`kubernetes-workloads-v2`** do `MOD-INV` sở hữu (giữ nguyên T09.1 v1 không phá vỡ tương thích ngược):
- Thêm trường typed có giới hạn trên controller item (`Deployment`/`StatefulSet`): `updatedReplicas` (`int?`) và `progressingDeadlineExceeded` (`bool?`, tính từ condition `Progressing=False` với `Reason=ProgressDeadlineExceeded` — **không** trả raw conditions hay message provider).
- Thêm ánh xạ sở hữu workload–pod tối giản (chỉ tên/UID workload sở hữu được chuẩn hóa từ `ownerReferences` → `ReplicaSet`/`StatefulSet` trong cùng namespace) để đối chiếu chính xác mọi Pod thuộc bản release.
- Giữ nguyên chuẩn hóa digest **`sha256:<64-hex>`** và toàn bộ ràng buộc TLS/SPKI/namespace UID/giới hạn kích thước của `ADR-0016`.

### 5.2. Điều kiện đạt `Verified`

Sau khi `Execute` hoặc `Rollback` kết thúc với `exitCode == 0`, `MOD-DEP` gọi kênh đọc **read-only `MOD-INV` v2** (dùng credential `inventory.readonly.v1` độc lập) với `verifyTimeout <= 180 s`. Một bản triển khai chỉ đạt **`Verified`** khi **đồng thời** thỏa mãn cả 5 điều kiện:

1. **Đúng phạm vi & độ phủ quan sát hoàn chỉnh (bắt buộc):** `targetId` và `namespace` khớp chính xác `ExecutionPlan`; top-level **`coverage == "complete"`**; mọi resource set bắt buộc (`Pod`, `Deployment`, `StatefulSet` theo kế hoạch) có `status == "observed"` và `coverage == "complete"`. Bất kỳ tập nào `partial` (vượt trang/có continue token) hoặc `unavailable` (per-kind `403`/lỗi) **tuyệt đối không** đủ điều kiện `Verified`.
2. **Hiện diện đầy đủ mọi workload mục tiêu:** mọi workload (`Deployment`/`StatefulSet`) được khai báo trong `ExecutionPlan` đều phải xuất hiện trong snapshot (không bỏ sót workload nào).
3. **Thế hệ mới nhất đã áp dụng và không hết hạn tiến độ:** trên từng workload mục tiêu, `observedGeneration >= generation` và `progressingDeadlineExceeded == false`.
4. **Sức khỏe sẵn sàng hoàn chỉnh:** trên từng workload mục tiêu, `desiredReplicas > 0`, `updatedReplicas == desiredReplicas`, `readyReplicas == desiredReplicas`, và `availableReplicas == desiredReplicas`.
5. **Khớp đúng OCI Digest `sha256` trên toàn bộ Pod thuộc workload:** tập Pod thuộc từng workload mục tiêu có đúng `desiredReplicas` Pod đang `podPhase == "Running"` và `podReady == true`, và **mọi** container thông thường trên tất cả các Pod đó (và không còn Pod dư mang digest cũ đang chạy) đều có cả `declaredDigest` lẫn `reportedRuntimeDigest` khớp **chính xác** digest **`sha256:...`** đã pin trong `ExecutionPlan` (hoặc digest của phiên bản đích trong trường hợp `Rollback`). Sai lệch digest lập tức đánh dấu `VerificationFailed` kèm audit cảnh báo.

## 6. Giao diện HTTP đề xuất (`schemaVersion = 1`)

Tất cả endpoint tuân thủ chuẩn bảo mật hiện có của `Kordra.Api` (session xác thực, `Origin`, `X-Kordra-CSRF`, `Idempotency-Key`, `If-Match` ETag mạnh, `Cache-Control: no-store`, đóng giới hạn body `<= 16 KiB`):

| Method & Path | Mục đích | Mã trả về chính |
|---|---|---|
| `POST /api/v1/environments/{environment}/deployments` | Tạo `ExecutionPlan` bất biến ở trạng thái `Planned` (digest `sha256`, quyền `deployment.request` + `release.read`) từ T11 Release Intent đang `frozen`/`granted` | `202 Accepted` (+ `ETag`), `400`, `401`, `403`, `409`, `422`, `503` |
| `POST /api/v1/deployments/{deployment}/rollback` | Tạo `ExecutionPlan` rollback bất biến mới ở trạng thái `Planned` (quyền `deployment.rollback`, **chưa tự duyệt và chưa thực thi**) nhắm tới `targetDeploymentId` đã `Verified` còn giữ revision | `202 Accepted` (+ `ETag`), `400`, `401`, `403`, `404`, `409`, `412`, `422`, `503` |
| `POST /api/v1/deployments/{deployment}/approvals` | Cấp/từ chối T13 `ExecutionApproval` cho kế hoạch deploy hoặc rollback (quyền `deployment.approve`, bắt buộc SoD khác người tạo kế hoạch, TTL hữu hạn) gắn cứng `planHash` | `202 Accepted` (+ `ETag`), `400`, `401`, `403`, `404`, `409`, `412`, `503` |
| `POST /api/v1/deployments/{deployment}/execute` | Khởi chạy workflow `helm.sandbox.deploy.v1` (quyền `deployment.execute`) hoặc `helm.sandbox.rollback.v1` (quyền `deployment.rollback`) sau khi kiểm tra lại T11 grant (với deploy) & T13 `ExecutionApproval` còn hiệu lực | `202 Accepted` (+ `ETag`), `400`, `401`, `403`, `404`, `409`, `412`, `422`, `503` |
| `GET /api/v1/deployments/{deployment}` | Đọc trạng thái, timeline `Attempt`, kết quả `ObserveVerify` và liên kết `AuditIntent` (quyền `deployment.read`) | `200 OK`, `401`, `403`, `404`, `503` |
| `POST /api/v1/deployments/{deployment}/reconcile` | Đối soát trạng thái `Unknown` dựa trên bằng chứng quan sát độc lập từ cluster (quyền `deployment.reconcile`) | `202 Accepted`, `400`, `401`, `403`, `404`, `409`, `412`, `503` |

## 7. Ma trận kiểm thử nghiệm thu bắt buộc (`DEP-E1..E4` & `DRV-C1..C4`)

- **DEP-E1 (Happy path):** `T11 approve (executionAuthorized=false) → T13 plan (sha256) → T13 ExecutionApproval (SoD) → execute (recheck T11 + T13 grants) → INV v2 complete observe (generation/updated/ready/available/sha256) → Verified` với chuỗi audit tương quan từ Release → T11 Approval → T13 ExecutionApproval → Workflow → Deployment.
- **DEP-E2 (Negative security & integrity):** sai tenant (`404`/`403`), thiếu `deployment.approve`/`deployment.execute`/`deployment.rollback`/`deployment.read`/`deployment.reconcile` (`403`), chỉ có `deployment.rollback` tự gọi `/approvals` hoặc gọi `/execute` khi chưa có `deployment.approve` từ người duyệt khác (`403`/`422`), T11 `ApprovalRequest` hết hạn hoặc bị thu hồi sau khi lập kế hoạch dù T13 `ExecutionApproval` còn hạn (`403`/`422`), chỉ có T11 approval mà thiếu T13 `ExecutionApproval` (`403`/`422`), artifact chỉ có `sha512` (`422 unsupported_digest_algorithm`), tráo byte file chart/values sau khi tạo plan (chặn pre-apply trước `exec`), xung đột GitOps controller (`409`), snapshot quan sát `partial`/`unavailable` (không bao giờ `Verified`), bad image hoặc sai `reportedRuntimeDigest` (`VerificationFailed`, không bao giờ `Verified`).
- **DEP-E3 (Non-zero exit, Timeout, Unknown & Rollback conflict):** mã thoát Helm khác `0` sau khi đã phát lệnh, timeout hoặc mất kết nối đều giữ `Unknown` (không chuyển thẳng `Failed`, không tự retry `Execute`, không tự rollback); gửi trùng `Idempotency-Key` trả kết quả gốc; rollback khi đang có thao tác `Unknown`, sai `If-Match`, hoặc `verifiedHelmRevision` đã bị pruned (`revision_pruned`) bị từ chối sạch (`409`/`412`/`422`).
- **DEP-E4 (Rollback & Sandbox E2E):** triển khai bản v1 `Verified` → triển khai bản v2 bad image (`VerificationFailed`) → kích hoạt rollback có quyền `deployment.rollback` + T13 approval về v1 → `INV v2` xác minh lại đủ độ phủ `complete`, `updatedReplicas == readyReplicas == desiredReplicas` & đúng digest `sha256` v1 → `Verified` + audit đầy đủ trên **1 sandbox Kubernetes cô lập cá nhân** với `HELM_DRIVER=configmap` và **0 quyền `secrets`** (tuyệt đối không chạm `LAB-01`).
- **DRV-C1..C4:** kiểm thử closed argument builder (bắt buộc `--atomic=false`, `--no-hooks`, `--history-max 50`, `HELM_DRIVER=configmap`; cấm shell metacharacters, `--post-renderer`, `--dependency-update`, remote URL), kiểm thử staging `0700`/`0400` + re-hash SHA-256 trước `exec`, kiểm thử capability mismatch, kiểm thử tách credential `deployment.helm.write.v1` vs `inventory.readonly.v1`.
