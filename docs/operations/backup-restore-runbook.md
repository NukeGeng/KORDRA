---
id: OPS-BACKUP
status: accepted
owner: NukeGeng
last_reviewed: 2026-12-31
---

# Runbook — PostgreSQL and audit backup / restoration

> Accepted scoped procedure for **12.3c D6 (`installation.restore` authority epoch advance)** on `2026-12-31`. Broader production RPO/RTO, PITR and object-store automation remain future production-readiness gates.

## Assets
PostgreSQL/Marten streams, workflow state, outbox/inbox, identity/role grants, secrets-provider configuration references, agent registrations, audit indexes, object storage evidence.

## Before production
Specify actual RPO/RTO, encryption, retention and regional policy; test PITR + object store restore in a separate environment. Document who can read backup (tenant/secret sensitive).

## Restore sequence (exercise)
Freeze write/dispatch; assess currently running side effects; restore DB to consistent snapshot; restore credentials/identities and audit/evidence; revalidate outbox/inbox and lease epochs; reconnect agents in safe-observe mode; compare actual targets before resuming mutations.

## Authority epoch after restore — Accepted procedure (12.3c D6)

A restore can bring back authority facts (sessions, grants, delegations, service registry) older than permits a worker may still hold. Every installation restore MUST execute the following exact steps before starting either `Kordra.Api` or `Kordra.ControlWorker`:

1. **Approval & quiescence:** The installation owner/maintainer (`NukeGeng` or designated installation custodian) issues a written operation approval naming the exact `installationId`, database target, backup snapshot hash and target service identity. Stop both `Kordra.Api` (browser + internal admission listener) and `Kordra.ControlWorker` completely; confirm exclusive installation `process.lock` custody and verify zero active runtime DB sessions on the restored database.
2. **Database restore:** Restore PostgreSQL to the approved consistent snapshot and verify database integrity, owner schemas and role grants before any runtime process starts.
3. **Offline authority-epoch advance via `service` CLI:**
   - Prepare a private offline service manifest (`rotate` on the active worker/API service with a fresh pin, or `revoke`/`bootstrap` when rotating keys after incident) bound to the exact `installationId`, `expectedDatabase` and `expectedRole` (`kordra_iam_service_admin` member).
   - Run `Kordra.Api service inspect <private-manifest> <private-admin-locator>` with API and Worker stopped; record the exact canonical `ManifestHash` for maintainer sign-off.
   - Run `Kordra.Api service apply <private-manifest> <private-admin-locator> <approved-sha256>` with API and Worker stopped. `iam_workflow.apply_service_manifest` locks `iam_workflow.authority_fences`, increments `authority_epoch` atomically and commits the matching `AUD` intent (`iam.service-manifest`) and `app.iam_authority_clock_floors` advance on the same root.
4. **Independent verification before restart:**
   - Confirm `service apply` returned `"status":"success"` with `AuthorityEpoch` strictly greater than the restored snapshot's pre-restore epoch.
   - Confirm the durable `AUD` `iam.service-manifest` receipt matches `manifestId` and canonical hash, and confirm `app.iam_authority_clock_floors.admitted_utc` is not behind trusted host UTC by `> 1 s`.
   - Only after verification passes may the operator restart `Kordra.Api` and then `Kordra.ControlWorker`. Under the fence, pre-restore permits are rejected as follows: permits already present in the restored snapshot fail with `KD005` (`epoch_changed` / epoch mismatch) because the offline manifest incremented `authority_epoch`, whereas permits issued after the backup snapshot (whose rows are absent from the restored database) fail earlier with `KD003` (`permit_mismatch` / missing permit row).

### Exact scoped acceptance — 2026-12-31
NukeGeng explicitly approved this D6 `installation.restore` procedure on `2026-12-31` so `AuthorityWriterRegistry.Operations` marks `installation.restore` as `RunbookStepAccepted = true`. This acceptance governs the offline authority-epoch invalidation step only and does not authorize live production restores or relax LAB-01 observe-only rules.

## Verification
Check tenant membership/resource bindings, expected workflow/event counts, audit integrity, representative release queries, and full end-to-end recovery test. Record elapsed RTO and potential data gap; backup existence alone does not prove recovery.
