---
id: OPS-INDEX
status: proposed
owner: unassigned
last_reviewed: 2026-12-25
---

# Operations & Runbook index

> **Cần hướng dẫn cài đặt & sử dụng tổng thể từ đầu?** Xem **[Hướng dẫn tổng quan & sử dụng đầy đủ (docs/user-guide.md)](../user-guide.md)**.

Runbook phải có: **trigger**, blast radius, preflight, safe actions, verification, rollback/stop condition, escalation, evidence/incident link. Các file dưới đây là hướng dẫn thiết kế hoặc runbook local-pilot, không tự cấp quyền vận hành trên môi trường công ty.

## Runbook local-pilot đã có code & lệnh vận hành (`T01–T12`)

- [Local PostgreSQL setup and role access](local-postgresql-setup.md) — cài đặt PostgreSQL 15 cục bộ (`kordra`, `kordra_admin`, `kordra_app`, `kordra_test`).
- [Local Resource Policy v1](resource-policy-v1.md) — T06 offline manifest/impact/apply/recovery và guarded metadata/environment routes; vận hành thật cần phê duyệt riêng.
- [Local credential boundary v1](credential-boundary-v1.md) — T08 `connection-management` migration, CLI `credential inspect/apply` và ranh giới macOS Keychain child.
- [Kubernetes workloads v1](kubernetes-workloads-v1.md) — T09.1 đọc workload Kubernetes read-only (kiểm chứng synthetic, chưa mở cluster thật).
- [Nomad workloads v1](nomad-workloads-v1.md) — T09.2 kích hoạt local-pilot, trust/Keychain, giới hạn/hết hạn, kiểm chứng lab cá nhân và rollback an toàn.
- [Local Nomad lab](local-nomad-lab.md) — hạ tầng lab Nomad cá nhân độc lập (1 vCPU/2 GiB/15 GiB), tách biệt hoàn toàn với `LAB-01`.
- [Artifact registration v1](artifact-registration-v1.md) — T10 kích hoạt `KORDRA_ARTIFACT_*`, xác minh digest private registry và `artifact-recovery`.
- [Release approval policy v1](release-approval-policy-v1.md) — T11 `approval-governance` migration và CLI offline `approval-policy inspect/apply`.
- [Local release intent operations](release-intent-v1.md) — T11 kích hoạt cặp `KORDRA_RELEASE_*` / `KORDRA_APPROVAL_*` và đối soát `release-recovery`.
- [Queue / DLQ recovery](messaging-recovery-runbook.md) — T12.1 kernel triage, Unknown custody, bounded retry/retention và cleanup fixture (inactive).
- [Workflow / ControlWorker pilot](workflow-worker-pilot.md) — thiết kế vận hành T12.2–T12.4 đã accepted phạm vi hẹp; chờ 12.3d–f, chưa có runtime qualification.

## Runbook thiết kế mục tiêu (chưa triển khai execution plane)

- [Deployment & validation](deployment-runbook.md)
- [Rollback](rollback-runbook.md)
- [Agent offline](agent-offline-runbook.md)
- [Incident response](incident-runbook.md)
- [Backup / restore](backup-restore-runbook.md)
- [Credential rotation](credential-rotation-runbook.md)
