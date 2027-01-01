---
id: ENG-HISTORY
status: proposed
owner: unassigned
last_reviewed: 2026-12-25
---

# Feature change log and release-note discipline

## Policy
Thay đổi nghiệp vụ được ghi ở chính feature doc với evidence (PR/commit/version), **không tạo bản mô tả song song theo sprint**. Trang này chỉ giữ index timeline cho thay đổi cross-cutting/major.

## Changes
Sol clarification is tracked by FEAT-AMR-001 (ENG-TOOLING); existing router/config mapping is unchanged. No architecture decision, product authorization change or migration is required.

| Date | Change ID | Module / Feature | Source PR/Commit | ADR / contract | Migration impact | Owner |
|---|---|---|---|---|---|---|
| 2026-10-29 | FEAT-APR-001-T11-DOMAIN | MOD-APR / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Pure recorded-state transitions and reason codes only; no authorization, persistence or migration | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-DEADLINES | MOD-APR / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Pilot deadline, blocked-window and separation calculations; no grant or persistence | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-EFFECTIVE | MOD-APR / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Pure effective-state projection; no owner resolution, reader authorization or persistence | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-DURABLE-IAM | MOD-IAM / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Neutral durable principal facts without sessions; no grant resolution or authorization | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-DURABLE-COMPARE | MOD-IAM / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Compare exact persisted authority facts; ambiguous TEN nulls remain unavailable, no runtime permit | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-DURABLE-TEN | MOD-TEN / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Owner distinguishes direct invalidation from unresolved provenance; no action permit | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-PROVENANCE | MOD-TEN / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Classifies observed ancestor invalidation; malformed provenance remains unavailable | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-OWNER-INTEGRATION | MOD-IAM / MOD-TEN / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Isolated real-owner durable authority checks for both grants and principal disablement; no runtime permit | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-ROLE-EVIDENCE | MOD-IAM / MOD-TEN / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Distinguish changed or retired role from malformed evidence; no runtime permit | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-EVIDENCE-SCOPE | MOD-IAM / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Validates evidence scope and identity consistency; no trusted capture, persistence or authorization | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-REQUESTER-CAPTURE | MOD-IAM / MOD-PRJ / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Owner-interface requester capture and PRJ adapter; no runtime wiring or mutation | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-APPROVER-CAPTURE | MOD-IAM / MOD-PRJ / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Approver capture checks two exact environment permissions; PRJ adapter tested against isolated PostgreSQL | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-CAPTURE-INTEGRATION | MOD-IAM / MOD-TEN / MOD-PRJ / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Test-only HTTPS capture through actual session and owners; no approval endpoint or transaction | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-REQUEST-SCHEMA | MOD-APR / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Isolated request/decision/receipt schema and history guards; transaction and feature acceptance pending | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-REQUEST-STORE | MOD-APR / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Stages scoped request and decision under caller transaction; real two-transaction conflict test, runtime integration pending | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-DECISION-CONSISTENCY | MOD-APR / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Deferred request/decision consistency constraints plus corrective migration; tested only in isolated PostgreSQL | NukeGeng |
| 2026-10-29 | FEAT-APR-001-T11-EVIDENCE-CODEC | MOD-IAM / FEAT-APR-001 | Local uncommitted increment | ADR-0005, Release and approval v1 | Versioned session-free evidence serialization and scope validation; persistence integration pending | NukeGeng |
| 2026-10-23 | T08-DESIGN-ACCEPTED | MOD-SEC / FEAT-SEC-001 | Explicit maintainer design and isolated-fixture decisions; private exact proposal snapshots | ADR-0015 + Credential boundary v1 accepted for T08 only | No source/migration/Keychain execution; fixture permission excludes existing items and all provider network access. T08.1–T08.5 implementation pending | NukeGeng |
| 2026-10-23 | T08-CREDENTIAL-DESIGN | MOD-SEC / FEAT-SEC-001; IAM/INV/PRJ/AUD consumers | Local bounded design; no source/PR action | Proposed ADR-0015 + Credential boundary v1; exact approval pending | Defines local Mac Keychain child, offline SEC metadata and separate C/current SEC evidence. No dependency/runtime/Keychain operation or debt change; T07/checkpoints preserved | NukeGeng |
| 2026-10-23 | FOUNDATION-T07-BOUNDED-READ | MOD-INV / FEAT-INV-001; IAM/TEN/PRJ/AUD consumers | Local T07 branch; final private deterministic receipt | Accepted ADR-0012/admission v1; internal observation-only port; metadata wire v1 unchanged | Controlled-adapter actual-owner HTTPS proof; production defaults to local registry reader. No migration/dependency/provider operation; no debt added/closed or checkpoint replay | NukeGeng |
| 2026-10-22 | AMR-RECONCILE-REPAIR | ENG-TOOLING / FEAT-AMR-001 | Local owner-requested AMR repair | Existing AMR v4 local lifecycle; product ADRs unchanged | Fix contradictory reconciliation input types; preserve exact prior checkpoint snapshots; add optional digest-bound protected-file manifests and read-only drift diagnostics; retain reconciled findings in recovery. No model/review dispatch, product replay or baseline reset. T03 provider findings remain pending | engineering-maintainers |
| 2026-10-21 | T02-CHECKPOINT-RECOVERY | MOD-AUD / FEAT-AUD-001; ENG-TOOLING / FEAT-AMR-001 | Maintainer-requested current-evidence adoption; local only, no commit/PR | Existing recovery contract; ADR-0012 unchanged | Separate completed evidence-recovery successor; original failed native T02 and six other historical checkpoints retained byte-for-byte. No replay, new AI review, production migration or T03 execution; existing 34 AUD/184 product tests remain scoped to isolated fixtures | NukeGeng / maintainer-requested reconciliation |
| 2026-10-21 | AMR-V4-COORDINATOR-EFFICIENCY | ENG-TOOLING / FEAT-AMR-001 | Owner-requested local tooling correction; no commit/PR | Current-session completion and inspected continuation contracts; optional evidence reuse | Current chat is default; optional native runner loses implicit ten-minute task cutoff and saves turn identity. Local continuation avoids repeated approval for already-authorized repository work. Historical checkpoints, routing, accepted product ADRs, review and production/merge boundaries remain unchanged; no T02 recovery executed | engineering-maintainers |
| 2026-10-21 | FEAT-AUD-001-T02-IMPLEMENTED | MOD-AUD / FEAT-AUD-001 | Local implementation and deterministic gates; no commit/PR | Accepted ADR-0012 and authority/admission-v1 T02 scope; no contract or ADR expansion | Append/lookup, canonical outcome hashing, same-transaction enlistment, end-to-end one-second append budget, 100 ms denial budget and additive AUD migration implemented. Isolated `kordra_test` migration, ACL, table/pool saturation, and deferred commit-failure tests passed; full gates passed (227 docs, 39 scope cases, 175 tooling, 48 Artifact, 17 IAM, 34 AUD, 85 Inventory Bootstrap, source mapping; zero-warning Release build). Original native T02 task remains failed after timeout without execution receipt; no recovery successor, production migration, commit, push or PR | NukeGeng / Luna implementation |
| 2026-10-20 | AMR-V4-EVIDENCE-RECOVERY | ENG-TOOLING / FEAT-AMR-001 | Local maintainer-requested recovery implementation; no commit/PR | Existing recovery contract extended; no product ADR/contract/routing change | Bounded `goal recover` creates a labeled successor from approved current evidence, keeps the original failure intact, rejects stale/unsafe evidence and invokes no AI; offline regression coverage in existing test_goal.py | Maintainer recovery authorization / Sol 6.1 Low implementation |
| 2026-10-20 | FEAT-IAM-002-T01-TEST-HARNESS | MOD-IAM / FEAT-IAM-002 | Local T01 follow-up; no commit/PR | ADR-0012 and contracts unchanged | Exact IAM column/ignored-field regression; missing database locators fail explicitly under pinned xUnit 2.9. Suite has 17 cases; deterministic results recorded separately from historical failed tasks. No runtime/schema change | Luna test author; Sol 6.1 Low continuation explicitly requested by maintainer |
| 2026-10-20 | FEAT-IAM-002-T01-IMPLEMENTED | MOD-IAM / FEAT-IAM-002 | Local implementation and deterministic gates; no commit/PR | Accepted ADR-0012 and T01 authentication/admission contracts | IAM principal/session persistence, additive migration, role-checked offline migrator and isolated tests implemented. Locked restore, zero-warning Release build, EF pending-model check, 16 IAM tests and full AMR gates passed. This does not complete the failed native T01 GOAL checkpoint or implement login/session endpoints | NukeGeng / Luna implementation |
| 2026-10-20 | FEAT-IAM-001-T06-RECONCILIATION | MOD-IAM / FEAT-IAM-001 | Post-acceptance documentation crosswalk; no commit/PR | Accepted ADR-0012, `local-authentication-v1`, `authority-admission-v1`; no new decision | Clarifies that the accepted single-process owner/U-D/audit protocol supersedes pre-ADR I2.7 open-decision wording for T01–T07 only. Keeps T06 dependent on T02/T04/T05 and inventory denied until real concurrency/HTTP handoff proof; no runtime changed | Luna implementation / product owner |
| 2026-10-20 | IAM-I2.7-BEHAVIOR-APPROVED | MOD-IAM / FEAT-IAM-001; TEN/PRJ/INV/AUD handoff notes | Local exact-content task acceptance under explicit conditional maintainer authorization | Bounded behavioral baseline only; reviewed hash and attribution in I2.7g; no ADR or concrete runtime contract adoption | Audit evidence wording and AMR v4 handoff corrected; custody/progress docs reconciled; source/tests unchanged | NukeGeng via conditional authorization; coordinator assessment |
| 2026-10-20 | IAM-I2.7-CUSTODIANS | MOD-IAM / FEAT-IAM-001 | Local GOAL checkpoint `KORDRA-OP-P0-IAM-CUSTODIANS-001` | NukeGeng assigned as human custodian for all eight decision areas; exact-content proposal review remains pending | No formal module-owner assignment, contract acceptance, source/test, runtime, permission, ADR, inventory or infrastructure change | NukeGeng (custodian; decisions pending) |

| 2026-10-23 | T06-RESOURCE-POLICY-RUNTIME | IAM-001 / IAM-002; PRJ / INV / TEN / AUD | Local implementation; source/test mapping and private T06 evidence | Accepted ADR-0012 / ADR-0014, resource-policy-v1 and admission-v1 | Fixed current policy/head, unique explicit binding/history, clock floor, owner facts, bounded audited U/D/actual HTTP, offline policy CLI/recovery and environment v2. Additive migrations tested only on isolated synthetic storage; no real provisioning/provider/merge. Wider workspace/list capability remains pending | NukeGeng |
| 2026-10-22 | T06-RESOURCE-POLICY-ACCEPTED | FEAT-IAM-001 / MOD-IAM; PRJ/INV/AUD consumers | Explicit maintainer approval; unchanged proposal hashes verified | ADR-0014 and Resource Policy v1 accepted for exact T06 scope | Design gate resolved; synthetic-test implementation approved. No product source, real migration, provider access, checkpoint completion or merge; historical proposal snapshots retained | NukeGeng / maintainer |
| 2026-10-22 | T06-RESOURCE-POLICY-DESIGN | FEAT-IAM-001 / MOD-IAM; PRJ/INV/AUD consumers | Local bounded design; no source commit/PR | Proposed ADR-0014 and Resource Policy v1 | Exact IAM policy/head, PRJ binding/history, fixed rules, atomic offline publication, U/D evidence and legacy-data/consumer migration specified; planned tests only, exact acceptance pending | NukeGeng |
| 2026-10-22 | PR10-AUDIT-SETUP-001 | MOD-IAM / FEAT-IAM-002 | PR #10 round-2 correction | Existing ADR-0012 and authority/admission-v1 | Enlistment setup/cancellation does not close admission before commit-protocol handoff. Two regressions reproduced the denial-triggered outage before correction; eight focused setup/budget/unknown-commit cases now pass, including an exception after actual commit. No schema/dependency/production change | NukeGeng |
| 2026-10-22 | PR10-IAM-CORRECTIONS | MOD-IAM / FEAT-IAM-002 | Local scoped review fixes; not published | Accepted ADR-0012 and existing authentication/admission v1 contracts | Correct exact command replay, fail-closed unknown commits, 16-reader admission, monotonic activity, 100 ms best-effort denial recording and installed TLS validation. Focused IAM tests passed; full gates tracked separately. No new schema/dependency, AI review or production operation | NukeGeng |
| 2026-10-21 | FEAT-IAM-002-T03-LOCAL-AUTH | MOD-IAM / FEAT-IAM-002; AUD and host consumers | This feature commit / PR | Accepted ADR-0012, local-authentication-v1, authority-admission-v1 | Explicit HTTPS loopback authentication, offline account operations, boot-scoped sessions, transactional IAM/AUD writes and additive IAM command migration. Local product tests 224/224, zero skips; exact PR-commit validation reported separately. Default health-only profile and denied inventory retained. Private checkpoint remains in_progress with original evidence; no production migration or merge authority | NukeGeng |
| 2026-10-21 | T02-AUDIT-REVIEW | MOD-AUD / FEAT-AUD-001 | This T02 source commit | Accepted ADR-0012 and authority/admission v1 | Immutable intent append/exact lookup, shared-transaction staging, additive ACL migration, 34 AUD tests; no history route or production migration. Original failed native checkpoint retained beside completed recovery | NukeGeng |
| 2026-10-21 | T01-PERSISTENCE-REVIEW | MOD-IAM / FEAT-IAM-002 | This T01 source commit | Accepted ADR-0012; local authentication v1 | IAM principal/session persistence, explicit IAM migrator, 17 IAM tests and disposable CI fixture; no login/API migration | NukeGeng |
| 2026-10-20 | ADR-0012-FOUNDATION-ACCEPTED | IAM-002, IAM-001, TEN-001, PRJ-001, INV-001, AUD-001 | Explicit maintainer approval of exact design hashes; no commit/PR | ADR-0012, local-authentication-v1, authority-admission-v1 and T01–T07 accepted | At approval time, implementation was unstarted; later T01 evidence is recorded separately. Exact document integrity was finally restored in DOC-IAM-RECOVERY-002; later client/release/provider/worker choices stay proposed | NukeGeng / maintainer |
| 2026-10-20 | DOC-IAM-RECOVERY-001 | MOD-IAM / FEAT-IAM-001 | Preserved snapshot plus successful historical deltas reconstructed pre-approval SHA-256 88c2a3a0297ee94da793a440029e11435390f74af9c511f387232f85b6e4faaf | Existing ADR-0012 and contracts unchanged; owner/approval annotations only | Restored I2.7a–I2.7g and decision provenance after a broad regex edit and incomplete base-only recovery. The first annotated reconstruction still differed from the accepted hash; DOC-IAM-RECOVERY-002 resolved that remaining integrity blocker | NukeGeng / document repair |
| 2026-10-20 | DOC-IAM-RECOVERY-002 | MOD-IAM / FEAT-IAM-001 | Exact preserved approval snapshot restored; canonical SHA-256 `88c2a3a0297ee94da793a440029e11435390f74af9c511f387232f85b6e4faaf`; no commit/PR | Existing ADR-0012, `local-authentication-v1`, `authority-admission-v1`; no design change | Replaced the first annotated reconstruction (`91c63cc...`) with byte-identical accepted input. The later T06 crosswalk is tracked separately as FEAT-IAM-001-T06-RECONCILIATION; original approval receipt/checkpoints remain unchanged | NukeGeng / document integrity repair |
| 2026-10-20 | CONTROL-PLANE-FEATURE-DESIGN | IAM-002 plus 14 existing owner features; architecture composition | Local bounded Architect design; no commit/PR/provider review | At handoff ADR-0012 and new v1 contracts were proposed; exact ADR-0012/T01–T07 scope was later accepted | Documentation only; existing runtime, accepted ADRs, checkpoints, clients and infrastructure unchanged | NukeGeng / bounded Architect author |
| 2026-10-21 | FOUNDATION-DESIGN-REVIEW | Foundation owner features | This prerequisite design commit | Accepted ADR-0012 and authentication/admission v1; later contracts stay proposed | No new product implementation; source and tests follow in separate T01/T02 commits | NukeGeng |
| 2026-10-19 | PR4-REVIEW-REPAIR | ENG-TOOLING / FEAT-AMR-001; local operations documentation | [PR #4 native review](https://github.com/NukeGeng/KORDRA/pull/4#pullrequestreview-5566543009) on `705c622` | Preserve legacy Architect design evidence before acceptance; require explicit task outcome and observed artifacts; align active v4 docs; clarify PostgreSQL teardown | Completed historical checkpoints stay readable; unfinished receipts lacking an outcome need explicit finalization without replay. No product architecture, ADR, permission or database change | engineering-maintainers |
| 2026-10-18 | OP-P0-ARCH-EVIDENCE | MOD-INV / FEAT-INV-001; Foundation architecture governance | Local experiment, verified native High task/re-review, full gates and contributor triage | Retained sandbox timeout; repaired local fixture reference omission; two forbidden-edge checks and 14 HTTP assertions; proposed ADR-0010 for actual local bootstrap | No product source adoption; API-local preference recorded; explicit ADR approval and IAM/provider/rights decisions remain pending | Maintainer/architecture/security acceptance required |
| 2026-10-18 | OP-P0-FOUNDATION-PREP | MOD-INV / FEAT-INV-001, MOD-PRJ / FEAT-PRJ-001 and MOD-SEC / FEAT-SEC-001; ENG-TOOLING evidence | Local continuation `KORDRA-OP-P0-FOUNDATION-001` from `2aa156f4`; verified Medium inventory/environment and High credential executions, full gates, stable native High reviews and contributor triage | Proposed I0 inventory/environment/credential seams; MOD-SEC ConnectionProfile ownership ambiguity fixed and re-reviewed; product source/mappings and ADR acceptance unchanged | No runtime/infrastructure operation; old failed checkpoints preserved without replay; DEBT-AMR-002 stable native-review gap resolved; High credential task completed after explicit resume; owner selected Kubernetes/Helm read-only design target; runtime decisions remain open | engineering-maintainers for task evidence; product owner remains unassigned |
| 2026-10-18 | DOCSYNC-V1.5 | Product planning / existing module registry / ENG-TOOLING governance | Local `codex/docs-sync-v1-5` from verified `2aa156f4`; [integration evidence](doc-health.md) | 12 proposed documents; OP-01–OP-10, OP-P0–OP-P4 and all 43 A–F groups; ADR-0008/0009 and product contracts unchanged | Documentation sync plus checker-only draft discovery fix; preserve banner/domain and original GOAL outcomes; reconcile merged PR #1/CI and owner-only repository policy; no runtime, LAB change, license selection or release acceptance | engineering-maintainers for integration; product/architecture/rights owners remain explicit decisions |
| 2026-10-17 | AMR-GOAL-P2-REMEDIATION | ENG-TOOLING / FEAT-AMR-001 | PR #1 follow-up; 110 AMR tests and full local gates passed on working tree | Existing private goal checkpoint; no public API, product contract, ADR or permission change | Local tooling only; scope drift blocks completion; direct coordinator receipts remain unsupported and documented; no production operation | engineering-maintainers |
| 2026-10-16 | AMR-V3-MANUAL-SWITCH | ENG-TOOLING / FEAT-AMR-001 | Current working tree; checkpoint/model-switch regression tests and post-change native config discovery | Backward-compatible goal checkpoint control fields; statuses distinguish model switch, approval and technical block | Local-only; single-agent default; manual selection stays unverified without coordinator-session evidence; no product/production operation | engineering-maintainers |
| 2026-10-16 | AMR-GOAL-EXECUTION | ENG-TOOLING / FEAT-AMR-001 | Current branch; native smoke and E2E receipts recorded after validation | Existing local task contract extended with plan/checkpoint v1; no product ADR change | Private local checkpoints only; no production operations or auto-merge | engineering-maintainers |
| 2026-10-16 | AMR-SOL-6.1 | ENG-TOOLING / FEAT-AMR-001 | User clarification; working-tree regression in test_amr.py | Local contract v1 clarified: Sol exclusively means gpt-6.1-sol | None; no model fallback or product behavior change | engineering-maintainers |
| 2026-10-15 | BOOTSTRAP-DOCS | All proposed docs | initial scaffold | proposed ADRs | none | unassigned |
| 2026-10-15 | AMR-2.1 | ENG-TOOLING / FEAT-AMR-001 | Local working tree, no Git metadata; [evidence](ai-orchestration/testing-and-evidence.md) | New local artifact schema v1; no product ADR/contract changes | None; no public API/data migration | engineering-maintainers |
| 2026-10-15 | GIT-BOOTSTRAP | Repository / ENG-TOOLING | User-supplied [GitHub repository](https://github.com/NukeGeng/KORDRA); initial `main` history and `origin` setup | No product contract or ADR change | Local files preserved; private receipts excluded | engineering-maintainers |
| 2026-10-15 | F0-ART-I1 | MOD-ART / FEAT-ART-001 increment I1 | Branch feat/artifact-identity-foundation; local Release build/format, 48 domain tests, 47 Python tests, native diff review completed | ADR-0008 scoped bootstrap; new local digest contract; public APIs/messages unchanged | No storage, registration, infrastructure or data migration | engineering-maintainers pending product owner assignment |
| 2026-10-16 | ADR-0008-ACCEPTED | Foundation / MOD-ART / FEAT-ART-001 I1 | Explicit user approval: "Approve the scoped ADR-0008 bootstrap" | Accept .NET 10 and pinned test-only dependencies only; other ADRs remain proposed | No runtime deployment or automatic merge authorized | User / engineering-maintainers |
| 2026-10-16 | KORDRA-DOCS-V1.2-SOURCE | Architecture / ENG-TOOLING | Integrated ten source-architecture documents; native GPT-6.1 Sol High review findings reconciled; no source migration | Proposal assigned ADR-0009 because ADR-0008 is already accepted for the scoped bootstrap | No project, package, host, contract or product behavior changed; proposal and broad architecture checks remain proposed; existing Domain boundary test remains in CI | engineering-maintainers |

## Commit convention suggestion
`feat(module): ... [FEAT-XXX]`, `fix(module): ... [FEAT-XXX]`, `docs(module): ... [FEAT-XXX]` (workflow hỗ trợ GitHub/CI, không bắt buộc conventional commits nếu team có quy tắc khác).

When implementing, require linkage via PR fields and code mapping; this timeline is *not* an implementation evidence source by itself.

## Local continuation — 2026-10-18 (unpublished)

- ADR-0010 explicitly accepted by the maintainer for the exact local bootstrap scope. FEAT-INV-001/I1 now implements Inventory Contracts/runtime, loopback API and bootstrap tests; shared solution/CI ownership is recorded with FEAT-ART-001. No runtime packages, positive inventory ingress, IAM/provider or production behavior added.
- Retained initial failed checkpoint; repaired equivalent xUnit assertion, bounded macOS negative loopback probe and existing shared-owner tooling fixture without weakening guards. Fresh continuation passed 114 tooling/67 product tests, independent native Sol 6.1 High review and contributor triage. No debt added/closed by bootstrap; existing provider/native GOAL-control gaps remain open.
- Only after bootstrap acceptance, reserved 45 folders with proposed README files; no source moved or future projects created. Full source architecture ADR-0009 remains proposed. Local-account preference is a design input for FEAT-IAM-001, not ADR-0003 acceptance. No commit/push/merge, new remote CI or company operation performed.

- F0-OPP0-IAM-DESIGN / FEAT-IAM-001 / MOD-IAM: proposed local-account trust/authorization seams and decision readiness completed with verified native Sol 6.1 High execution, full existing gates and independent High review/triage. Only the owning feature changed during execution; no authentication/policy implementation, new schema/dependency, ADR acceptance or debt change. Local-account preference is recorded without extending production authority.

## AMR v3.1 — owner-approved engineering policy (2026-10-18)

FEAT-AMR-001 / ENG-TOOLING extends existing routing, native adapter, goal checkpoints and tests. Luna Max (`gpt-6-luna/max`) becomes the default normal developer; Sol High (`gpt-6.1-sol/high`) covers architecture/critical work, complex debugging and independent milestone review. Ordinary intermediate tasks defer PR review explicitly, with deterministic gates and contributor triage retained. Marked critical design requires pre-implementation native review/triage. Historical v3 receipts preserve their original selection/review obligations; no replay or product ADR acceptance.

[Bounded Incremental Review](ai-orchestration/bounded-incremental-review.md) defines manual three-request PR accounting, full/incremental SHA ranges, canonical grouped findings and escalation. Existing `amr.py validate-bir` is a deterministic validator, not a native hard cap or trigger controller. Default provider Code Review execution/enforcement remains unverified and DEBT-AMR-001/003 stays open. No remote setting, product runtime architecture or production approval changed. Actual check/review results are recorded in [runtime evidence](ai-orchestration/testing-and-evidence.md).

AMR v3.1 implementation review follow-up reproduced and repaired three findings: complete design-task digest binding, post-budget Sol/human resolution on a new head, and fresh-catalog enforcement of Sol retention exceptions. Source/test/contract/feature evidence stays in FEAT-AMR-001; current gates and independent follow-up review are required before handoff.

## Synthetic IAM proof and bounded-runner repair — 2026-10-18

- FEAT-IAM-001 / MOD-IAM: implemented only the authorized synthetic, test-private candidate policy and 66 permit/deny cases in the existing bootstrap suite. Full local gates pass 141 tooling/133 product tests; formatting and native High design/execution/post-review plus contributor triage completed. No product IAM project, API, dependency, database or schema adoption; ADR-0003/0009 remain proposed.
- FEAT-AMR-001 / ENG-TOOLING: corrected bounded-runner context so background GOAL coordination commands cannot be mistaken for the scoped implementation task. Native developer instructions and compact parent-validated task/source/design facts preserve locks and receipt/approval guards. Regression tests and live IAM continuation validate recovery. Old no-op/failed attempts remain unaccepted history.
- Reconciled feature/module/permission/ADR/roadmap/traceability and engineering contracts. Added open DEBT-AMR-004 for safely retaining terminal native-failure diagnostics; no existing provider/native-GOAL-control debt closed. No commit/push/merge, remote CI claim or company operation.

## 2026-10-18 — Maintainer acceptance of narrow ADR-0003

- FEAT-IAM-001 / MOD-IAM: recorded the explicit human acceptance of the reviewed permission/trusted-scope baseline, with exact pre-acceptance proposal hash and native review identity. Updated decision index, feature/module, permission evidence, roadmap and traceability; preserved historical proposal/PoC evidence.
- No policy code/test behavior, product source, schema, dependency, authentication/storage or API-access change. ADR-0009 stays proposed. No debt added/closed, merge, remote publication or infrastructure operation. Next: reviewed concrete authority-contract proposals before any runtime adoption.

## 2026-10-19 — AMR v4 Architect / Developer / Reviewer

FEAT-AMR-001 / ENG-TOOLING replaces the v3.1 Sol-driven GOAL review loop in the existing router and checkpoint implementation. Sol High is bounded to architecture design and critical defect debugging; Luna Max owns normal GOAL execution, tests, deterministic gates and feature PR preparation; Codex Auto PR Review is the separate default PR reviewer. `goal validate`, `goal accept` and milestone completion no longer run AI reviews. The BIR ledger defaults to one review, permits at most three, rejects duplicate/unchanged revisions and escalates exhausted blockers to the human maintainer.

Checkpoint schema remains v1. Completed v3/v3.1 receipts retain their historical evidence and obligations; an unfinished old task records a narrowly scoped review-policy migration when explicitly validated/accepted, without replay or alteration of execution/model receipts. Updated FEAT-AMR-001, AMR contract/guide/workflow, AGENTS.md, WORKFLOW.md, tests and this traceability/change log. Product architecture, accepted ADRs, permissions, provider settings, merge and production authority are unchanged. This migration deliberately ran no AI review; exact deterministic gates and current runtime capability evidence are recorded in [AMR v4 validation](ai-orchestration/testing-and-evidence.md#amr-v4-policy-migration--2026-10-19).

## 2026-10-19 — AMR PR-trigger role-boundary correction

The maintainer confirmed that a Sol High session manually posted the `@codex review` trigger for PR #4 round 2 on `4821ea3`, although Sol is not assigned PR work. Codex completed its provider review with no findings; that request remains consumed as BIR round 2/3, while the initiating action is recorded as out of policy. GitHub attributes the comment to the connected account and does not expose the originating model session. Root cause was the missing prohibition on Sol-originated GitHub PR review actions and the mistaken assumption that only the provider's reviewer role mattered. FEAT-AMR-001, AGENTS.md, WORKFLOW.md, the AMR contract/guide and BIR procedure now limit manual PR-review actions to Luna or the human maintainer. This is an instruction/ledger safeguard only: provider controls and a hard trigger block remain unverified; no controller or provider setting changed. See the [incident record](ai-orchestration/bounded-incremental-review.md#recorded-role-boundary-incident--2026-10-19).

## 2026-10-19 — FEAT-INV-001 Linux fixture recovery

Corrected the compiled architecture fixture's sanitized Linux .NET environment after the first PR CI run failed during NuGet migration-mutex initialization. The child process now receives existing isolated HOME/CLI-home directories and a private Linux `XDG_RUNTIME_DIR`; the forbidden assembly-edge checks and empty package-source boundary are unchanged. Targeted macOS and full sanitized Linux SDK 10.0.400 tests passed locally; hosted docs and product CI passed on implementation SHA `38da931edae3c36182c46712502b242598f9e0da` ([docs](https://github.com/NukeGeng/KORDRA/actions/runs/39188847531), [product](https://github.com/NukeGeng/KORDRA/actions/runs/39188847534)). This does not complete FEAT-INV-001 registration or authorize provider/cluster access. No contract, ADR, dependency or product runtime change.

## 2026-10-19 — BIR initiator evidence validation

Codex Auto PR Review finding 4310757940 on PR #5 showed that BIR schema examples and fixtures did not require the initiator fields already specified by the role-boundary correction. FEAT-AMR-001 now uses BIR schemaVersion 2 for AMR v4 and validates trigger/role combinations, Luna session evidence and maintainer authorization evidence. The validator rejects missing or disallowed declarations but does not authenticate asserted evidence or block direct provider actions. Historical v3.1 schemaVersion 1 validation remains compatible; older v4 ledgers require an evidence-preserving migration. No product architecture, provider setting, trigger controller or production operation changed. PR #5 passed both required GitHub checks and Codex Auto Review round 2 on exact head `1b642273d4df6fd741dfb2fb4c56b28df1d23173`, then the maintainer merged it as `6ed810ebff94a74bb03c7af4e23731a3cbd48cdb`; see [exact-head evidence](ai-orchestration/testing-and-evidence.md#pr-5-merged-verification--2026-10-19).

## 2026-10-19 — FEAT-IAM-001/I2.7 owner reconciliation draft

Prepared a proposal-only reconciliation across the existing TEN, PRJ, INV and AUD feature specs. I2.7 remains incomplete pending named human custodians and exact-content maintainer review; grant-resolution ownership, freshness/revocation consistency, audit durability and disclosure rules remain unresolved. All affected features stay proposed and source/test mappings are unchanged. AUD owns append-result and durable-receipt semantics; IAM links to that definition. Reversal covers the linked owner handoffs and roadmap/traceability/history references. This authorizes no login, positive inventory path, provider access, dependency, ADR or product runtime change.

`python3 docs/tooling/amr.py gates --base 6ed810ebff94a74bb03c7af4e23731a3cbd48cdb` passed locally: scope (39/39), 159 tooling tests, locked restore, Release build (0 warnings/errors), 48 Artifact + 85 Inventory Bootstrap tests, and source mapping (no source changes). Strict docs reported 220 Markdown files in this local workspace (0 errors/warnings); the PR tree has 219 tracked Markdown files, while the local scan also sees one ignored local-only account document. `git diff --check` passed. These existing product tests do not validate IAM runtime authority; no IAM runtime tests were added. Remote CI and follow-up review for the corrected PR head are pending.

## 2026-10-20 — Clients repository/submodule setup

The owner explicitly requested extracting all existing `clients/` into an independent repository mounted at the same root path. Narrow ADR-0013 (originally numbered ADR-0012) records that decision without accepting ADR-0009. FEAT-CLIENTS-001 preserves clients-only Git history and publishes the scaffold to KORDRA-Clients, with its own AGENTS/WORKFLOW, Product revision reference, six negative/standalone tests, CI and solo-maintainer PR protection. The existing Website is not moved.

Product now tracks a pinned gitlink, validates only the approved submodule path/URL, checks a clean remote checkout in `clients-pin` CI and isolates frontend edits from backend docs/context identity until a deliberate pin update. Nine actual-Git regressions cover malformed/escaping declarations, wrong/dirty/missing checkout, pin changes, traversal and ownership. The original single-owner mapping test initially failed on the newly co-owned files; its repair now asserts that both owner documents are required, retaining the negative gate. Existing AMR role/routing, Product permissions/runtime and completed checkpoints remain unchanged. Current setup evidence and remaining provider/merge boundaries are in the [operating guide](clients-development.md).

## PR #9 integration and review corrections — 2026-10-21

Merged current main, preserving both Foundation evidence and the Clients split; the conflicting Clients ADR identifier is now ADR-0013 with historical provenance. FEAT-IAM-002 fixes inherited runtime access to IAM migration history through an additive migration. FEAT-AUD-001 links cleanup to the original deadline and bounds the caller wait while stalled cleanup retains resource ownership. Existing authentication/admission contracts, dependencies and architecture decisions are unchanged. Source fixes and deterministic evidence do not constitute independent follow-up review or human merge approval.

## T04 local implementation — 2026-10-22

FEAT-IAM-001 / MOD-IAM implements versioned exact-current RoleDefinition owner persistence, offline audited publication and BCL Contracts. FEAT-TEN-001 / MOD-TEN implements isolated tenant/member/assignment persistence, explicit founding authority, grantor-ceiling/provenance checks, expiry/revocation/suspension, replay-safe receipts and atomic AUD composition. Common technical admission and existing trusted IAM time remain shared; no session-cookie entitlement or role-name branch is added.

New targeted tests cover the owner boundary and negative/recovery paths; source/test mappings and shared-owner feature records are updated. Accepted ADR-0012, public v1 schemas, product architecture and AMR policy remain unchanged. No AI review, PR trigger, real tenant/account provisioning, runtime database migration, positive TEN/inventory route, provider call or company operation was performed. Full validation evidence follows in the traceability record; future T05/T06 wiring remains explicit.

T04 validation correction: expanded IAM model/table assertions to include role definitions; distinguished required Host references from incidental Debug-only transitive references; serialized shared PostgreSQL test projects in CI and the deterministic gate. Release execution passed 281 Product and 168 tooling tests with zero skips. No test, failure budget or negative assertion was removed. Final acceptance still requires the fresh stable-content gate receipt described in traceability.

## PR12 exact TEN receipt replay — 2026-10-23

FEAT-TEN-001 fixes finding 4345647477: exact subject-bound committed receipts reconcile before mutable TEN permission checks, preserving active trusted IAM subject checks and ordinary authorization for fresh commands. Three regression cases cover self-suspend, self-membership revoke and self-assignment revoke; original failures were reproduced before repair. No product architecture, permission contract, database migration, extra AI review or operational authority changes.

## 2026-10-20 — FEAT-IAM-001/I2.7 custodian assignment

The maintainer assigned NukeGeng as human custodian for all eight decision areas in the I2.7 register. Updated the owning feature, roadmap, traceability and change history while preserving the 2026-10-19 proposal record. Formal module ownership, grant resolution, lookup provenance/freshness, revocation consistency, audit durability, disclosure semantics and exact-content approval remain unresolved. No source, tests, runtime IAM, API, permission, ADR, positive inventory ingress or infrastructure changed; I2.7 remains a proposal and no product authorization is inferred from this assignment.

## 2026-10-20 — FEAT-IAM-001/I2.7 conditional maintainer approval

The maintainer requested document assessment and explicitly authorized approval if suitable. Corrected audit records to prove recorded intent/eligibility only, removed stale mandatory independent-native-review wording contrary to AMR v4, and fixed a typo. The coordinator then accepted the corrected I2.7a–I2.7g content as a bounded behavioral baseline using that conditional authority; no claim of personal exact-file inspection by the maintainer or self-approval by the Architect is made. The canonical I2.7g record preserves the pre-decision file hash, exact task/content identities and scope. Reconciled the existing custody register with TEN/PRJ/INV/AUD handoff notes, roadmap and traceability. This resolves the bounded design approval, while actual authentication/storage/consistency/audit mechanisms, limits and formal implementation ownership stay open. No ADR, permission, source/test, API or infrastructure change; no debt added/closed.

Revalidation of the corrected proposal passed the existing AMR gates against base `63a7951f48b4441e880defaf315c3755ff79842b`: strict docs (219 Markdown files, 0 errors/warnings), scope (39/39), 159 tooling tests, locked restore, Release build (0 warnings/errors), 48 Artifact + 85 Inventory Bootstrap tests and source mapping (no source changes). The 19 I2.7 scenario rows remain planned assertions. Decision/status annotations and linked documentation reconciliation follow that accepted receipt and receive final documentation/whitespace validation; unchanged product source/test evidence is reused. This was the user-requested coordinator document assessment; no additional native AI-review session, provider PR review, commit, push or merge was invoked.

## Comprehensive product design package — 2026-10-20

The maintainer approved the larger architecture/delivery direction and requested feature design for Luna implementation. The bounded current Sol 6.1 High turn authored one delivery composition, separate local-account feature, scoped runtime ADR-0012, four shared/client contracts and T00–T14 implementation handoff; 14 existing owner features gained concrete milestone slices and acceptance cases. Strategic approval is recorded separately from exact new technology/contract/state-machine adoption. Existing I2.7 behavior approval and all historical checkpoint evidence remain valid.

The proposed first runtime choices compare framework Identity/EF/Npgsql against custom/auth-store alternatives, specify owner data and numeric bounds, single-process admission/revocation/audit behavior, boot-scoped sessions, trusted local provisioning and strict same-origin HTTPS. Later provider/distributed-worker decisions remain named gates. No source/test/package/CI configuration, account/database, client/submodule, provider or production change. No new debt closed/added; no local AI/PR review, PR comment, commit, push or merge occurs in this Architect task. Design checks and evidence limits are recorded in the handoff; full implementation gates belong to Luna at the stated boundaries.

## 2026-10-20 — FEAT-IAM-002 T01 persistence implementation

Implemented the approved persistence-only T01 slice: IAM principal/session EF model, additive migration, loopback role-checked context factory, separate offline IAM migrator, isolated PostgreSQL tests, and exact project/source mapping. Extended the existing Inventory architecture graph test to recognize the accepted project graph and pinned-package allowlist without relaxing forbidden-edge rules. Locked restore, Release build with 0 warnings/errors, EF pending-model validation, 16 IAM tests (including an isolated `kordra_test` migration round trip and a read-only `kordra_app` privilege probe), and full local AMR gates passed: 159 tooling, 48 Artifact, 85 Inventory Bootstrap and 16 IAM tests, plus docs/scope/mapping. No production schema was migrated or modified. The native T01 checkpoint remains failed with no completion receipt; its sandbox-limited execution was not replayed or retroactively accepted. Login/session behavior, audit, owner data, authorization, protected inventory and T02–T07 remain incomplete. No commit, push, PR, merge or independent AI review was performed.

## 2026-10-21 — FEAT-AMR-001 mapped output-path support

Fixed the existing AMR plan/dispatch path so a feature can declare exact new or existing write targets under its `planned_source_paths`, `planned_test_paths` or `planned_doc_paths` before those files exist. Input paths remain existing owner-mapped files; writes remain restricted to the task's explicit `write_paths`, with symlink/traversal/private/cache checks and observed-artifact validation intact. Regressions cover output mapping, unsafe targets, and initializing/reloading a plan around creation of a mapped file. Targeted AMR/GOAL suites passed (73 and 84 tests); full gates passed before the final traceability/history and T01 status reconciliation and must be rerun against the final tree. No product architecture, model route, checkpoint or provider review behavior changed.

## PR11 main reconciliation — 2026-10-23

FEAT-AMR-001 keeps merged T03 audit setup/unknown-commit fixes intact and retains historical AMR notes during conflict resolution. Codex findings 4343932365/4343932372 are addressed by deletion-aware continuation artifacts and Markdown-only Architect inputs/outputs/writes, with before/after regressions. No new runtime architecture, routing, dependency or automatic review is introduced; historical checkpoints retain their obligations.

## T05 local PRJ/INV implementation — 2026-10-22

FEAT-PRJ-001 / MOD-PRJ implements catalog ownership/lifecycle, explicit environment classification/policy and association persistence. FEAT-INV-001 / MOD-INV adds target metadata owner persistence and exact matching PRJ association. Host composes both owners and AUD atomically under the common gate; owner preparation never commits independently. Approved EF/Npgsql pins, additive offline migrations, runtime/test role guards, BCL Contracts and source mappings are retained.

28 new targeted PostgreSQL cases and four architecture cases passed; tests include real second-owner save failure, rollback of both owners/audit, unknown outcomes, no implicit grants, explicit absence, cross-tenant/project FKs, current policy and association mismatch. Nested PE type names now include declaring types instead of colliding on compiler-generated short names. T04 snapshots/evidence are preserved for feature-scoped commits. No new ADR decision, route/provider enablement, production migration, real provisioning, AI review or PR side effect. Final gate/publication status follows the dated traceability record.

## PR13 documented PRJ migration locator — 2026-10-23

FEAT-PRJ-001 fixes finding 4345619894 by correcting the environment-variable spelling. The regression reproduces the missing-locator error, then confirms the documented variable reaches target validation without opening a connection. Main/T04/TEN review corrections remain intact during T05 integration; no migration, dependency or architecture change.

T06 validation correction — 2026-10-23: updated the Host PE-reference expectation to include the existing TEN Contracts used by accepted owner-port composition. The exact Host dependency assertion and all module isolation/cycle checks remain active; no product runtime reference or accepted architecture was changed by this correction.

## PR14 P1 effective provenance expiry — 2026-10-23

FEAT-TEN-001 / MOD-TEN corrects 4355763873 by returning minimum expiry while validating all provenance branches. IAM scoped facts and grantor ceilings inherit the result through existing contracts. Failure and unbounded-valid states remain distinct. Synthetic stored-state regressions reproduce and prevent protected handoff after upstream expiry; ordinary grant ceilings and accepted bounded transport remain intact. No new dependency, schema/ADR/permission change, checkpoint replay, real operation or additional AI review. PR14 P2 remains separate and unresolved.

## PR14 P2 offline bind readiness — 2026-10-23

The existing offline policy coordinator now checks status/effective/expiry for fresh binds before staging and before commit. Ten regression failures were reproduced before repair. Known rejection rolls back IAM/PRJ/AUD state; exact committed receipts and inactive disabling publication remain legitimate. No dependency, migration, ADR, permission, provider operation or extra AI review is added. PR14 P1 correction remains intact.

## PR14 deterministic PostgreSQL timestamp fixture — 2026-10-23

FEAT-TEN-001 corrects the new provenance regression fixture after Linux artifact-domain failure 39915294133: use deliberately fractional-microsecond input and reload the stored expiry for expected values. This preserves exact assertions and detects the original P1; no production source, contract, migration, accepted ADR, test count, skip or authority boundary changes.

## 2026-10-24 — T08 approved credential boundary implementation

Implemented accepted ADR-0015 T08.1–T08.5 in existing SEC/ConnectionManagement: metadata/immutable references/revision history, additive migrations, offline exact-hash commands and SEC/IAM/AUD receipt reconciliation; IAM current dependency U/C/D and bounded broker with native read-only child IPC. Added synthetic SQL/HTTPS/process fault/architecture tests and isolated Mac Keychain conformance. Runtime native bindings cannot create/delete Keychain items; fixture mutation stays in tests. Source mapping, runbook and consumers are updated. Current API files retain their behavior under grouped folders. Final local evidence/source identities remain private; no existing credential/provider access, startup migration, PR action or historical checkpoint replay. Product serial test timeout is 300 seconds with deterministic regression coverage; all other gate budgets remain unchanged.

## PR15 known launch failure correction — 2026-10-24

FEAT-SEC-001 fixes provider finding 4366071511: a completed failed/null helper launch stays unavailable and releases its slot; pending launches/unconfirmed exits still fence admission. Added lifecycle and actual-owner HTTPS regressions for slot reuse and unrelated protected reads/writers. No schema, dependency, permission or ADR change; see the [owner evidence](../features/connection-secrets/features/secret-binding.md#pr15-known-launch-failure-correction--2026-10-24).

## 2026-10-24 — T09.1 workload-first provider design proposal

Recorded the owner's Kubernetes-workloads-first choice and prepared proposed ADR-0016/Kubernetes workloads v1 with INV/IAM/SEC boundaries, exact TLS/identity/RBAC/read limits, managed-header residual, disclosure freshness and bounded implementation/acceptance slices. No Product code, dependency, accepted ADR or credential/cluster operation changed. Exact design approval is still required; Helm and OBS health remain later slices.

## 2026-10-24 — T09.1 exact design accepted

NukeGeng approved ADR-0016 and Kubernetes workloads v1 for T09.1a–d. Recorded exact pre-annotation hashes and the private owner decision receipt, annotated the narrow accepted T08 managed-header supplement and handed T09.1a to Luna. No substantive design change, Product implementation/test execution, PR action, checkpoint replay or live operation is part of recording this decision. T09.1e remains separately gated.

## 2026-10-24 — T09 Nomad lab setup and provider proposal

Created the owner-authorized isolated 1-vCPU/2-GiB/15-GiB personal VM, verified the pinned Ubuntu image/Nomad archive, enabled local TLS/ACL and issued new privately stored lab tokens. Confirmed direct read-only access/denials and a completed synthetic non-root exec job. Prepared proposed ADR-0017/Nomad workloads v1 to address provider differences before Product code. Accepted Kubernetes design, Product source, Clients/Website/services and historical checkpoints are preserved; no PR/AI review or company operation.

## 2026-10-24 — Exact T09.2a–d Nomad design acceptance

NukeGeng approved ADR-0017 and Nomad workloads v1 for T09.2a–d. Verified both files against the frozen proposal hashes before annotation, preserved original bytes/decision privately, marked the exact design accepted and annotated the narrow T08 Nomad managed-header supplement. Updated existing owner/index/roadmap/handoff records for Luna to start T09.2a without repeat approval or Sol review. No Product code/tests, lab/credential mutation, PR action, company operation or checkpoint replay was performed in recording this decision. T09.2e remains separately scoped.

## 2026-10-24 — T09.2a trust and compatible admission implementation

Implemented immutable Nomad installation trust/configuration with strict schema, custody, canonical digest, explicit loopback mode and malformed/foreign-input tests. Added config/scope-bound authority v3 with explicit legacy v1/v2 shapes, preserved SEC digest and an optional finite UTC result cap checked at disclosure. Unregistered configured plans remain denied by existing Host composition. Product source/test ownership mapping is updated; no new package, endpoint, network call, Keychain read or checkpoint replay. The owner explicitly authorized this Sol Medium implementation exception.

T09.2a also refreshes only the two changed working-tree source fingerprints in the existing resource-policy OpenAPI artifact; schemas and HTTP fields remain unchanged. Strict trust URL tests reject empty userinfo and dot-segment normalization.

## 2026-10-24 — Complete active T09 Nomad implementation and own-lab proof

Implemented bounded Nomad read transport/sanitized projection, immutable trust registry and opt-in guarded HTTPS endpoint through existing SEC/IAM/AUD U/C/D. Added private installed configuration fields, exact DTO/HTTP/OpenAPI artifacts, TLS/protocol/projection/current-authority regressions and a source-bound runbook. Initial TLS policy also disables AIA/revocation downloads before the custom callback; no SDK/package/project or provider write path. The recorded personal case passed native Keychain → current U/C/D → live Nomad with only the newly created lab token/store, then verified store cleanup. Company systems, Clients/Website and permanent installation provisioning remain outside this implementation. Final deterministic gates and PR/CI evidence are separate; no local AI review or manual PR review trigger was run.

## T09.1 Kubernetes implementation — 2026-10-24

FEAT-INV-001 with IAM/SEC/AUD now implements accepted ADR-0016 T09.1a–d in existing projects: immutable private namespace trust, pinned bounded six-GET transport, Pod/Deployment/StatefulSet/DaemonSet projections, configured workloads route and current U/C/D with freshness caps. Nomad T09.2 remains a separate adapter; metadata and legacy authority serialization are preserved. Exact source/test mappings are in the INV owner feature, wire artifacts in Kubernetes workloads v1 and operator custody/rollback in the runbook. Current-session evidence is private under .amr-local/t09/kubernetes/; final gates and PR/CI/review identities remain distinct. No checkpoint replay, local AI review, new package/project, Clients change, production operation or ADR approval is performed. Kubernetes live T09.1e, Helm/OBS health and complete OP-P0 remain outside implementation acceptance; do not report the entire broader T09 vision as qualified.

## PR17-INV-NAME-001 — Kubernetes workload-name compatibility, 2026-10-25

Codex PR17 P2 identified that the projection incorrectly reused the 63-character DNS-label bound for workload-name segments. The repair uses Kubernetes DNS1123 subdomain syntax with the existing 253-character total bound, retaining nonempty/alphanumeric segment boundaries, lowercase ASCII and duplicate/namespace checks. Namespace and container-name limits remain 63. Regression coverage includes 64/253-character names for all four kinds, long dotted segments, malformed/254-character names, unchanged container/namespace limits and actual-owner HTTPS U/C/D disclosure of long Deployment/DaemonSet names. No schema, permission, provider operation, dependency or accepted ADR changed. Before-fix reproduction: all eight valid long-name cases failed. Final gates/commit/remote review remain separately recorded under .amr-local/pr17-name-fix/; the original finding is not marked independently cleared before current-head follow-up.

## 2026-10-25 — T10 bounded artifact registration design proposal

FEAT-ART-001 with IAM/TEN/PRJ/SEC/AUD: inspected main b70def1, existing digest/runtime/contracts and private checkpoint; recorded the owner's private OCI/Docker Distribution preference. Added proposed ADR-0018/Artifact registration v1, owner acknowledgments and T10.1a–f handoff/ART10-01–16 acceptance. Specifies project identity/permissions, typed SEC/global native-reference allocation, fixed-origin bounded content checks, ART-only EF persistence and durable current-authority receipts/recovery. Wider release, tag, CI, deploy and live registry/Keychain work remain outside scope. No accepted ADR, runtime source/package/permission, AMR routing, checkpoint, Clients or infrastructure change; no debt added/closed. Documentation checks and exact proposal hashes are private .amr-local/t10-design evidence; no routine Product suite, AI review or PR action in this Architect task.

## 2026-10-25 — Exact T10.1a–f design acceptance and reusable session instruction

NukeGeng approved ADR-0018 / Artifact registration v1 after the exact T10.1a–f question. Verified all 14 frozen proposal-file hashes, saved original bytes/decision privately, then annotated acceptance and owner/index/handoff/status records without substantive design changes. Added a reusable current-session Developer instruction in the existing handoff; no new CLI runner, service, scheduler, model switch or AMR policy change. Covered slices need no repeated design approval or extra Sol review. No Product code/test execution, credential/registry access, migration, checkpoint replay, commit or PR action; no debt added/closed.

## 2026-10-25 — T10.1a pure identity and staged receipt implementation

FEAT-ART-001 / MOD-ART under accepted ADR-0018. Added immutable validated identity/platform/manual declaration, explicit canonical business/scoped-idempotency hashing and staged terminal receipt guards in existing Domain/tests, with no new dependency/project or role/network capability. Native Sol 6.1 Medium is explicitly authorized by the active GOAL. Local Domain 111/111, existing architecture 5/5 and project format passed; source is uncommitted and the complete T10.1a–f/ART10 acceptance remains pending. Existing AMR child plan stays pending because its current-session completion supports Luna only; real Medium observations are recorded without model substitution or checkpoint replay. No debt added/closed, additional AI review, PR, real registry/Keychain or database operation.

## 2026-10-25 — T10.1a ART persistence and offline migration

Added approved ART Contracts/runtime/tests with EF 10.0.11/Npgsql 10.0.3, own history/migration, immutable SQL and exact-scope deferred claim FK, and a store that only stages into the caller transaction. Added the guarded artifact-management offline migrator/locator regression and exact shared solution/assembly/project graph; restored lockfiles add only the ART project closure. Targeted 31 ART plus 6 architecture tests and zero-warning Release build passed. Synthetic SQL row work is rolled back in kordra_test. Real installation DDL, artifact HTTP/current authority/SEC/provider integration, T10.1b–f completion and feature publication remain pending. No accepted architecture/routing change, extra AI review or debt change.

## 2026-10-25 — T10.1b current project authority and shared capacity

Added exact project artifact actions without default grants, PRJ current identity lookup denying inactive/ambiguous IDs, Host owner-port adapters and IAM partial current-authority digest/expiry validation. Extracted one technical capacity pool into existing Security and kept inventory using it; no legacy hash/wire change. Refreshed only T09 OpenAPI source bindings. Targeted 100 IAM/admission/role, 4 PRJ owner and 31 T09 HTTP/schema tests passed; these are not completed artifact U/C/M/D or full ART10 evidence. Native Medium is explicitly authorized; no extra AI review, schema migration, product endpoint, infrastructure operation or debt change.

## 2026-10-26 — T10.1c typed SEC and offline registry administration

FEAT-SEC-001 / MOD-SEC under ADR-0018 adds typed registry metadata/global native reference allocation, metadata-only backfill and exact typed-owner constraints. Both writers participate atomically; old inventory digest/native IPC stays unchanged. Existing broker shares helper capacity across kinds. Added stopped-API registry-credential inspect/apply with current tenant/project revision and SEC/IAM-floor/AUD receipt reconciliation. Targeted 15 metadata/broker and 16 command/migration tests passed; actual isolated schema rollback/deletion verified. Full gates/publication and T10.1d–f remain separate. No real provider/secret operation, model-policy change, additional review or debt.

## 2026-10-26 — T10.1d ART verifier core

FEAT-ART-001 / MOD-ART adds strict private registry trust, fixed-origin bounded TLS GET/direct-auth transport and a manifest/index/config content projector under accepted ADR-0018. Synthetic public-verifier TLS plus negative transport/trust/protocol tests bring the ART module to 135 passing cases. Added a SEC migration conflict-history rejection case in a disposable UUID schema; three migration cases pass. Checkpoints and unrelated drafts remain unchanged. No HTTP artifact route, current-authority mutation orchestration, real provider access, extra AI review or debt change; T10.1e–f/publication remain pending.

## 2026-10-26 — T10.1e query/transaction components

Added ART cursor/detail/key queries, Host current project/registry/SEC binding digest and atomic ART/AUD/floor transaction, project-specific query U/D and one-use caller-bound pre-header response commitment. Added actual commit-phase observation to existing AUD transaction, exact Host ART graph/lock updates and 44 targeted owner/component regressions. Real commit/ACK tests retain only fresh UUID synthetic append-only history in kordra_test. No endpoint activation, real provider/secret/provisioning, new architecture decision, AI review or debt change. Registration U/C/M/D, activation/readiness, actual HTTP/recovery and final conformance/publication remain active approved scope.

## 2026-10-26 — T10.1e registration core and schema/rollback guards

FEAT-ART-001 / MOD-ART with Host/SEC/AUD adds exact Pending ownership, current U/C/M/D registration orchestration, bounded cancellation/failure bookkeeping, per-attempt verification/declaration persistence and fresh historical replay. Added metadata-only minimum v1 ART/SEC capability checks; ART Down refuses catalog/history deletion. The existing ART test assembly references Host for component fixtures; no friend assembly or provider bypass flag was added. Provider-unavailable versus content-mismatch classification preserves safe 503/422 behavior. Twenty-two synthetic PostgreSQL/TLS component cases passed; positive authenticated native/HTTP/recovery and final conformance/publication remain pending. No real target/secret/provisioning, new accepted ADR, review session or debt change.

## 2026-10-27 — T10.1e HTTP and stopped recovery

Wired project-scoped artifact HTTP, strict request parsing and optional local runtime configuration. Added synthetic real-session/Keychain-helper and exact-plan stopped-recovery tests, including actual lost commit ACK and inconsistent audit evidence. Added local runbook and source-bound wire artifacts. No actual installation migration, existing secret or live registry operation was performed. Final feature validation and PR remain pending.

The first full T10 gate exposed ten existing resource-policy HTTP tests whose source hash still pointed to the previous authentication guard. All ten reported the same hash mismatch; the source-bound resource-policy snapshot was refreshed without changing its schemas, and a representative actual-owner compatibility test passed. Recovery's offline command now acquires the same installation lock without loading the API TLS key, registry configuration or Keychain. Eleven recovery tests passed, including a live synthetic helper and custody lock isolation. The full gates must be rerun on the final tree.

## 2026-10-27 — T11 bounded design for human decision

FEAT-APR-002 / MOD-APR, FEAT-REL-001 / MOD-REL and FEAT-APR-001 / MOD-APR: expanded proposed ADR-0005 and added Release and approval v1 with exact policy/neutral ports/permission scopes, canonical release-intent, review-selection guard, queue/state/SoD/expiry, atomic audit/floor/idempotency/recovery, strict HTTP and additive owner persistence. Updated module/consumer specs, indexes, roadmap, traceability and dependency-ordered Luna handoff. Main bc91c2a is the verified merged T10 baseline; no T11 implementation exists. Explicit limitation: pilot Development/Test approval of release intent, never deployment/worker authority. Design acceptance, real source/tests/migrations and operational access remain separate. Documentation validation/frozen proposal evidence is private under .amr-local/t11-design; no Product test run, GitHub PR action, extra AI review, accepted-ADR rewrite or debt closure.

## 2026-10-27 — T11.0 APR policy domain partial increment

FEAT-APR-002 / MOD-APR: NukeGeng accepted ADR-0005 and Release and approval v1 for T11.0–T11.3; original pre-annotation hashes and human decision are recorded in ADR-0005/private receipt. In the user-authorized current `gpt-6.1-terra/xhigh` turn, added BCL-only APR Domain policy parser/canonical bytes/hash and a Domain test project, mapped owner paths, and added both to the solution/architecture graph. The focused 18 cases and actual solution XML/restore graph check passed; no claim of complete T11.0. No APR runtime/store/migration, policy provisioning or permission grant was added. Existing T01–T10 runtime and historical checkpoints remain intact. No additional AI review, PR or infrastructure access. Remaining: strict manifest/owner ports, permission catalog, persistence/SQL, offline custody, atomic audit/floor, recovery and complete feature gates; then REL and approval decisions.

Additional local T11.0 evidence: manifest closed-shape/ordered-binding canonicalization brings APR Domain to 27 focused passes; the exact seven project/environment release permission pairs have 14 IAM definition-rule passes; the neutral PRJ environment reader has 2 isolated kordra_test PostgreSQL passes. Prior full gate passed docs/scope/tooling/clients/restore/build/mapping but failed three fixture-dependent Product cases due missing env; those three were rerun individually with the previously authorized UUID synthetic Keychain fixtures and read-only kordra_app privilege probe and passed. That earlier full gate remains failed; individual reruns do not retroactively make it pass. No store, migration, policy publication or T11 feature completion is claimed.

A configured full-gate attempt after the local T11.0 increments failed one synthetic native-Keychain integration test after roughly 2 seconds; the exact case passed immediately in isolation and fixture deletion was verified. Docs/scope/tooling/clients/restore/build/mapping passed; the product gate remains failed, so no feature completion or PR readiness is asserted. The reason for the intermittent native failure is not yet established and existing deadlines are unchanged.

T11.0 continuation, gpt-6.1-terra/xhigh: APR policy persistence and guarded offline inspect/apply are implemented locally under accepted ADR-0005. Focused results: 28 Domain, 11 isolated APR PostgreSQL, 12 offline coordinator, 2 PRJ reader and 1 migration-guard cases; 6 XML/PE architecture cases, locked restore and EF pending-model check passed on the tested inputs. Audit-only durable evidence without a corresponding owner receipt and extra binding history now fence instead of producing success. The UUID custody test uses the existing process lock without TLS/Keychain. Only kordra_test synthetic data was written; no real installation migration or policy publication. The separate AMR plan KORDRA-T11-APR-POLICY-20261027 exists; goal step rejected the user-authorized Terra profile because its current route expects Luna, so no successful CLI dispatch/finish is claimed. Full current-content gates and PR review remain pending.

T11.0 exact-source feature gate subsequently passed: docs/scope/mapping, 218 tooling, locked restore, Release build and 1,220 Product cases with one separately scoped live Nomad skip. The synthetic native Keychain test that failed in an earlier gate passed both targeted recheck and this full run; the intermittent cause remains unproven. Accepted APR policy code is locally implemented, not yet independently reviewed or merged. No real installation migration or policy publication. The Terra user exception is evidenced by native turn context; the AMR CLI plan remains pending because its fixed route rejects Terra and no false completion receipt is created.

## T11.1 release draft and owner ports — local increment, 2026-10-27

FEAT-REL-001 under accepted ADR-0005: Terra xhigh implemented BCL-only draft identity, NFC/scalar label validation, creator/version replacement, and the exact independent release-selection-v1 preview-hash vector, plus neutral ART/PRJ/INV owner readers for exact scoped facts. No public API, persistence, frozen subject, permission grant, or deployment is created. Targeted evidence: 8 REL Domain tests, 1 ART and 3 PRJ/INV owner tests on isolated kordra_test; 6 actual XML/PE architecture tests; locked restore, docs and source mapping passed. New approved source remains local and uncommitted until T11.1 is complete. PR #20 T11.0 was checked at head 5c1691647c5cbc3f6f0216824013a28291ce7d21: three required hosted checks succeeded; Codex automatic PR-open review completed without findings, and the PR remains open for human merge. AMR plan KORDRA-T11-REL-DOMAIN-20261027 is pending: CLI goal step rejects the user-authorized Terra route; actual turn context and partial evidence are retained privately, no fabricated completion. Full T11.1 gates, PR and future T11.2–T11.3 are outstanding.

## 2026-10-27 — T11.1 local atomic mutation increment

FEAT-REL-001 / MOD-REL and MOD-AUD add closed mutation commands, scoped replay evidence and a non-registered shared REL/AUD/IAM-floor transaction component. Isolated synthetic PostgreSQL checks cover successful and unknown commit, pre-commit failures, authority/owner/policy changes and audit mismatch. This is not an activated endpoint or a completed feature; actual session U/D, stopped recovery and final gates remain. No real installation migration, cluster action, PR review or deployment was performed.

## 2026-10-27 — T11.1 bounded reads and recovery evidence

Added owner-scoped release history reads, strict closed wire parser and private stopped-recovery plan/reader for synthetic validation. Receipt insertions bind boot and invocation; deterministic AUD intent IDs bind scoped idempotency identity. SQL migration was applied only to isolated kordra_test. Prior synthetic receipts without boot/invocation cannot be certified as recovered. Recovery CLI, real stopped custody proof, API U/D and full feature gates remain pending. No live resource or product database operation occurred.

## 2026-10-27 — T11.1 opt-in HTTPS and evidence validation

FEAT-REL-001 / MOD-REL adds bounded U/M/D coordination, owner-scoped history queries, explicit paired runtime activation, offline migration/recovery commands and source-bound wire artifacts. Synthetic real HTTPS tests cover session, CSRF, scoped permission, create/edit/replay and policy-backed freeze/retire. A full gate passed on the preceding source tree (218 tooling; 1,403 Product passes and one separately scoped live Nomad skip). After that gate a PostgreSQL two-connection next-Draft race test was added and passed; final current-tree gate must run again. Lost caller acknowledgment is simulated after a real commit; no actual transport-level lost ACK is claimed. No real installation migration or production action occurred.

## 2026-10-29 — T11.2 approval evidence validation

FEAT-APR-001 adds an independent codec hash vector and a test-only real-session capture and isolated PostgreSQL storage round trip. Seven codec cases and the capture/storage case passed; the transaction was rolled back. Four additional tests passed for caller-owned APR transaction enlistment and target/role rejection. Product approval endpoints, shared mutation/audit coordination and final feature validation remain incomplete.

## 2026-10-29 — T11.2 approval receipt candidate

FEAT-APR-001 adds an owner-scoped command receipt store and an isolated PostgreSQL replay/conflict test. The store reports evidence candidates only; audit matching, fresh authorization, atomic coordination and recovery are not implemented by it.

## 2026-10-29 — T11.2 stored authority revalidation

FEAT-APR-001 adds the IAM stored-evidence adapter: canonical scope/principal binding precedes fresh persisted-principal and exact grant checks. Sixteen focused codec/authority cases and an isolated real-session/PostgreSQL owner test passed. A compile error in the previously interrupted test was corrected. This adapter does not grant actions; API coordination, AUD/floor atomicity and complete T11 validation remain pending.

## 2026-10-29 — T11.2 bounded approval owner queries

FEAT-APR-001 adds exact installation/tenant/project/environment-scoped request detail and queue reads with detached owner evidence, bounded history and scoped stable cursors. The isolated PostgreSQL query test passed. This is an API prerequisite; current eligibility and audited disclosure are still required before exposing results.

## 2026-10-29 — T11.2 closed approval input and command hashes

FEAT-APR-001 and FEAT-REL-001 add bounded approval input decoding and the accepted approval actions to the existing release-command-v1 hash utility. Request-scoped ETags, reason catalogs and canonical routes are checked; five parser cases and nine unchanged REL hash cases pass. Independent vectors cover request/grant body identity. HTTP coordination, atomic audit/floor and recovery remain pending.

## 2026-10-29 — T11.2 explicit revoker authority

FEAT-APR-001 adds transient revoke capture requiring current session, trusted PRJ ownership, active principal and exact revoke/read grants with role denies and original expiry. Revoke facts cannot be encoded as durable requester/approver evidence. Forty-five targeted cases pass, including the actual HTTPS/IAM/TEN/PRJ capture fixture; product approval endpoints remain uncomposed.

## 2026-10-29 — T11.2 transient authority comparison

FEAT-APR-001 captures exact current session and Project/Environment revisions alongside scoped grants, using an internally constructed snapshot. Rechecking compares the complete authority selection, including original validity. Twenty-nine capture tests pass; changed owner revisions, replacement session and operation mismatch are rejected. The record is transient and grants no action; transactional U/M/D wiring remains incomplete.

## 2026-10-29 — T11.2 durable use admission

FEAT-APR-001 adds unregistered approval Use admission using the existing shared AUD/IAM-floor transaction and gate. Durable U plus fresh authority/time is required to construct a one-use action-bound ticket. The real-session HTTPS/PostgreSQL fixture passes for missing grant, durable U, single consumption, precommit setup failure and simulated unknown committed U. Approval commands now have internal construction and read-only fields. M/D, endpoint activation and complete feature validation remain pending.

## 2026-10-29 — T11.2 current approval subject

FEAT-APR-001 adds an unregistered request/grant subject reader over REL owner queries and current catalog/target/artifact/policy selection. Only scoped Frozen content with an unchanged subject hash is eligible. The exact parsed policy travels with that selection for subsequent deadline calculation. The real HTTPS/PostgreSQL case passes for Draft, eligible Frozen, foreign scope, changed environment revision and Retired. Approval mutation coordination remains incomplete.

## 2026-10-29 — T11.2 approval mutation transaction

FEAT-APR-001 adds the unregistered one-ticket mutation coordinator with scoped replay/AUD matching, exact Frozen/current policy and requester checks, original deadline/SoD enforcement and shared APR/AUD/IAM-floor commit. The integration fixture covers request/replay, stale version, explicit self-allowed grant and revoke; it exposed an audit-owner prefix collision with REL readiness. APR now uses approval-m- while retaining exact key/body binding, and REL retirement is verified afterward. M failure/concurrency coverage, readiness, D, public endpoints and recovery remain pending.

## 2026-10-29 — T11.2 fresh effective approval state

FEAT-APR-001 adds current eligibility projection from original deadlines, retained authority snapshots and fresh Frozen owner/policy facts. Expiry/terminal summaries avoid old permitting dependencies; malformed scope/time or unavailable evidence cannot become Granted. Window transitions return a fresh display boundary. The real-owner fixture covers Pending/Granted/Invalidated/Revoked; five focused cases cover original expiry, terminal decisions, scope and clock rollback. Audited disclosure, public endpoints and final conformance remain pending.

## 2026-10-29 — T11.2 audited mutation disclosure

FEAT-APR-001 adds closed detail payload construction and D authority/effective-state revalidation with payload hash/size audit and IAM floor before handoff. Successful M/replay outcomes bind their U ticket through internal construction. The real-owner fixture and test-owned sink pass for 201/200, safe Pending/Revoked payload and post-audit expiry withholding. No public approval route or caller-bound HTTP committer is enabled. Read/list paths, full failure coverage, schemas and recovery remain outstanding.

## 2026-10-29 — T11.2 caller-bound HTTPS response

FEAT-APR-001 adds the exact-session/environment HTTP response committer with route/query/hash/deadline and monotonic clock validation at handoff. Twelve focused cases cover one-shot success and wrong caller/target/transport/content/time rejection. The real-owner fixture sends approval replay bytes over actual HTTPS through its test-only probe with ETag/no-store. Public approval routes, read/list readiness/recovery and complete feature gates remain pending.

## 2026-10-29 — T11.2 audited approval history reads

FEAT-APR-001 adds transient exact approval-read capture, bounded list projection and an unregistered U/D read coordinator using shared capacity and caller-bound response handling. Thirty-one targeted and actual-owner cases pass, including real HTTPS list/detail without list subject/authority leakage. Test readiness checks only fixture migrations plus REL readiness; complete production APR readiness, contract-route activation, failure/scale conformance and recovery remain incomplete.

## 2026-10-29 — T11.2 readiness and bounded mutation execution

FEAT-APR-001 adds read-only APR schema/ACL/history/AUD readiness and replaces the fixture-only adapter. Actual PostgreSQL accepts complete history and rejects an installation missing receipts or audit. The full mutation executor uses existing shared capacity and bounded U/M/D with unknown-outcome fencing; the real HTTPS replay path passes. Two component cases verify exhausted capacity, failed readiness, released completed reservations and cancellation while work remains unresolved. Public contract routes, recovery and broader fault/scale conformance remain pending.

## 2026-10-29 — T11.2 canonical approval route composition

FEAT-APR-001 now composes local-pilot services and canonical request/list/detail/grant/reject/revoke routes under the existing paired release/APR opt-in. Additive PRJ environment identity resolves trusted parent scope under capacity/admission. Source-bound OpenAPI and closed field fixtures accompany the routes. Actual HTTPS verifies create/read/grant/revoke and duplicate/terminal/CSRF/session/foreign-scope negatives; isolated PostgreSQL verifies owner collision denial. Recovery, new-process startup, full conformance and final gates remain pending.

## 2026-10-29 — T11.2 stopped approval recovery implementation

FEAT-APR-001 adds closed recovery plans, custody-bound receipt reads, exact stopped owner/AUD inspection/apply and an approval-recovery entrypoint. Readiness prevents inconsistent installations from certifying no-commit. The shared plan hash domain is retained; REL and APR parsers now reject each other’s actions. Seven parser/vector cases and a stopped API/PostgreSQL fixture pass for confirmed/no_commit and wrong evidence/hash. Custody/process checks use explicit doubles in that fixture; installed-command/native custody and new-process acceptance remain outstanding. No decision or history is mutated by recovery.

## 2026-10-29 — T11.2 lost PostgreSQL mutation acknowledgment

FEAT-APR-001 reuses the existing isolated COMMIT-response stream fault in the canonical approval HTTPS flow. The transport confirms COMMIT and discards the actual PostgreSQL acknowledgment; the API aborts without success, admission fences and independent owner reads retain exactly one grant and two request/decision receipts. Stopped API fixture recovery confirms that grant without another mutation. Both normal and lost-reply variants pass; recovery still uses explicit custody/process doubles and is not installed/native-custody acceptance.

## 2026-10-29 — T11.2 race, precommit failure and native fixture custody

FEAT-APR-001 adds concurrent canonical grant/reject HTTP coverage with exactly one decision and stale-version rejection. Injected precommit audit-stage failure preserves Pending/history and healthy admission, then recovers as no_commit. The normal macOS case uses an isolated native installation lock plus a test-owned live/exited child PID for real quiescence checks. Four variants pass. Installed CLI/new-process acceptance, independent schema validation, scale/further conformance and final gates remain outstanding.

## 2026-10-29 — T11 complete assessment and invocation reconciliation

The first complete gate run was source-stable: tooling/build/docs passed, while Product tests exposed a missing KORDRA_AUDIT_TEST_CONNECTION_STRING in the agent invocation and five stale T09 host source-hash checks after APR composition. The failed receipt is preserved. Correctly configured Audit tests pass 39 cases; the five T09 cases pass after updating only current host hashes. Fresh complete gates remain required. Read-only kordra metadata confirms REL/APR are absent, and no installed identity exists; idempotent migration SQL has been generated privately for review only, never applied.


T11 local contract conformance follow-up (2026-10-29): approval mutations now return 404 for a scoped absent/foreign request or absent release subject only after parent authorization. Stale/non-Frozen subjects return 409, policy/current-authority denial returns 403, and 422 remains reserved for qualification rejection; unrecognized eligibility failures remain unavailable. Canonical HTTPS variants cover all three absent decision routes, absent request subject and retired-subject conflict. No schemaVersion, permission, ADR or operational authority changed. The earlier full local gate passed (218 tooling; 1,555 Product passed and one optional live Nomad test skipped); final evidence must follow the changed source revision, not reuse that older success as current.


## Authorized local bootstrap evidence — 2026-10-29

After the owner's separate explicit local operational approval, the existing DbMigrator applied all nine accepted owner migration sets to the approved loopback `kordra` target as `kordra_admin`, under a newly created private canonical installation identity and exclusive migration custody. Preflight found no app tables and no other database sessions. A private custom-format backup was listed and fully extracted successfully before the change; this is archive verification, not a restore rehearsal. No destructive Down, trigger bypass, role creation, user enrollment, grant, provider connection or existing Keychain secret access occurred.

Native installed REL/APR recovery executables now have successful `inspect`/hash-bound `apply` evidence for synthetic `no_commit` plans. Both reject a live test-owned old process and an incorrect approved hash. This closes the previously missing installed-command no-commit path; confirmed mutation recovery remains covered by the isolated durable-owner fixture, not a live installation mutation. Runtime catalog probes confirm no database/schema CREATE rights and no immutable REL/APR-history mutation rights; both owner datasets remain empty.

Fresh installed API startup correctly rejects a new self-signed localhost certificate that macOS does not trust. Native trust validation remains unchanged. A separate owner decision on temporary SSL/localhost-only user trust is pending; no trust-store change has occurred. Successful installed startup/restart and the final conformance/publication gate therefore remain pending. The temporary configuration has a synthetic startup-only denylist, permits no account enrollment and enables no external provider. It is acceptance configuration, not a production-ready identity installation. Private bootstrap/backup/CLI receipts are retained outside Git; certificate/private locator contents and installation identity are not published.


## Installed certificate verification follow-up — 2026-10-30

The separately approved temporary user-domain SSL/localhost trust operation completed after native macOS authentication. Native SSL verification then passed, but the unchanged installed .NET certificate-chain check rejected startup with `UntrustedRoot`; the certificate had a private key and matched localhost. This is not a completed startup/restart test. .NET 10's [Apple chain implementation](https://raw.githubusercontent.com/dotnet/runtime/v10.0.0/src/native/libs/System.Security.Cryptography.Native.Apple/pal_x509chain.c) creates a Basic X.509 policy; the observed SSL-only trust result must not be substituted for a successful .NET chain result.

The temporary SSL trust was removed successfully and native verification rejected the certificate again; the same no-trust state was rechecked on resume. No trust operation or API remains running. The private certificate/configuration is retained for bounded acceptance, with no account enrollment, grant, external provider or production claim. Historical pending decision, resolved by the subsequent explicit owner approval: the owner had not approved temporary Basic X.509 trust: the previous response requested a pause. Ordinary GOAL continuation does not expand trust authority. Keep startup/restart and final feature publication pending; do not disable validation, silently broaden trust, rerun applied migrations, or treat old deterministic receipts as fresh evidence.


## Current local installed acceptance — 2026-10-30

The owner explicitly approved temporary Basic X.509 user trust for the exact new, non-CA localhost acceptance certificate after the SSL-only trust limitation was demonstrated. With the unchanged native chain/hostname/EKU/validity checks, the installed `Kordra.Api --profile local-pilot` executable completed two distinct process starts and clean shutdowns. Each served verified HTTPS `/health/live` (200), denied anonymous REL/APR route requests (401), and excluded recovery while runtime custody was held. Read-only durable evidence shows two distinct startup audit invocations and one persisted installation clock floor; no principals, grants, release revisions or approval requests were created. Authenticated business transitions remain evidenced by the isolated HTTPS/current-owner tests, not these anonymous installation probes.

The exact temporary trust was removed immediately afterward. Native Basic and SSL verification both reject the certificate again, and no API listener remains. The private startup-only configuration/certificate remains offline; it is not a usable unattended or production-ready installation. This resolves the earlier pending Basic-trust decision and native startup/restart evidence gap without modifying TLS validation or runtime architecture. Earlier progress paragraphs are dated evidence snapshots, not current blockers. The separately scoped live Nomad case remains outside this acceptance. Final content gates, hosted CI/Codex Auto PR Review and human merge are separate and must not be inferred from these operational checks.


2026-10-30 — PR #21 hosted source mapping correction: FEAT-APR-002 now records the FEAT-APR-001 additions in its shared context/factory/snapshot, domain and offline source directories. The initial hosted mapping check failed on 14 stale-owner entries; no Product source, mapping rule, policy contract, ADR or test is changed. Revalidate the actual committed PR range after committing this owner documentation update; working-tree success alone did not establish that gate.


## PR21-REL-POLICY-001 — freeze error classification

Codex Auto PR Review identified that REL freeze flattened missing/expired/denying policy into qualification rejection. Four actual HTTPS regression cases reproduced three wrong 422 responses while the Staging qualification case correctly stayed 422. The scoped fix preserves missing policy as 409 conflict, expired/denying policy as 403 denial and qualification/profile rejection as 422; unrecognized eligibility failure stays unavailable. It does not create a revision mutation or extra command receipt on rejection. Policy bodies/hashes, permissions and ADR-0005 remain unchanged; the published wire schema and its existing source bindings remain unchanged; the HTTPS regressions verify the accepted error behavior. Current regression/gate evidence and hosted follow-up are recorded separately; the finding is not declared independently reviewed or resolved merely because a fix is present.


## T12 design entry — 2026-10-30

T11 PR #21 đã merge thành main `69c5d86f3bc85a23636a475a8785543f1641df84`; reviewed/tested PR head `384449c8f07998add18f32078ceaf34e59e8cafc` có ba CI checks đạt và native Codex follow-up không có finding. Đây không phải chứng nhận deployment hoặc production readiness. [Thiết kế T12 tiếng Việt](../engineering/t12-design.vi.md) và [ADR-0019](../decisions/0019-durable-transport-workflow-bootstrap.md) hiện proposed: PoC MSG/EF/PostgreSQL/Wolverine đi trước adoption MSG/WFL/ControlWorker và distributed authority. Chưa triển khai, cài dependency, duyệt ADR hay thay đổi hạ tầng.


## T12.0 scoped approval recorded — 2026-10-30

NukeGeng duyệt ADR-0019 đúng phạm vi compatibility/fault PoC, candidate pins Wolverine 6.59.0, EF/Npgsql hiện có và test-only UUID fixtures trong kordra_test. Exact proposal hashes/approval receipt được lưu riêng; ADR-0019 được accepted cho scope đó, chưa triển khai và chưa có kết quả compatibility. Toàn bộ T12.1–T12.4, distributed authority, runtime ControlWorker và real-host/provider operations vẫn gated. Case runtime least-privilege chưa thể coi đạt bằng database-owner role; không có quyền tạo role bổ sung. Phiên Sol High hiện tại chỉ ghi nhận approval/handoff, không thực thi Developer task.


2026-10-30 T12.0 / FEAT-MSG-001: added the approved test-only package graph and fixture-target guard, eight no-connection tests passed. Existing Product package pins preserved; no DB/schema/runtime changes. This is an in-progress PoC, not durable messaging compatibility or completed T12. Runtime ACL proof remains gated on a genuine restricted fixture identity.


## T12.0 transaction probe — 2026-10-30

Added real PostgreSQL commit/rollback probes using two EF DbContexts on the same connection/transaction: synthetic owner state, audit and floor plus Wolverine durable envelope are invisible to a separate reader before commit and all commit/rollback together. The candidate's default Dynamic startup fails without a runtime compiler package; no fourth dependency was added. The current no-consumer publisher probe uses supported Static mode. This does not prove generated consumer loading, two-process delivery, inbox/ACK recovery or runtime DDL denial. Fixture setup may create tables only in each newly allocated UUID schema; cleanup is confined to that schema after stopping its own host, including error teardown.

The separately approved fixed role/schema has not been created: preflight found PUBLIC CONNECT on other databases, so per-role GRANT/REVOKE alone cannot enforce the approved database-only boundary. A concrete exact-role-only temporary HBA proposal is pending separate owner permission; no authentication configuration, pre-existing role/schema or Product database was changed.


## T12.0 isolated ACL probe — 2026-10-30

The owner separately authorized the exact disposable role/schema and four role-specific temporary HBA rules. The PostgreSQL probe allowed DML on its synthetic fixture table and denied schema/database DDL, foreign owner reads/writes and connections to other databases. The role had no privileged flags. Cleanup removed only that fixture role/schema/block, reloaded without restart and restored the original HBA SHA-256; all cleanup checks passed. This supersedes the earlier pending-HBA observation. Private evidence: `restricted-runtime-acl-receipt.json` under `.amr-local/t12-design/`.

This proves the database ACL boundary only. Wolverine startup with migrations disabled and actual restricted consumer execution remain unverified; the full PoC is still in progress. No production runtime, company infrastructure or existing data was changed.


## DRIFT-T12-001 — test transport schema escape (2026-10-30)

Owner: NukeGeng / FEAT-MSG-001. Expected: all fixture persistence and queue objects are confined to the newly allocated UUID schema. Observed: the first probes configured only envelope persistence; Wolverine native transport used its default `wolverine_queues` schema. The restricted-role run exposed the mismatch with SQLSTATE 42501. Earlier passing delivery results establish behavior but do not establish the approved schema isolation. This was a local test-fixture scope defect, not a Product runtime change.

Containment: stopped those runs, removed the exact authorized temporary role/schema/HBA block and verified the original HBA hash. ConfigureStorage now explicitly binds both transport and envelope storage to the case schema, with a regression assertion. Restricted startup/delivery must be rerun. Existing default-schema objects are retained for read-only attribution; do not drop or modify them without establishing ownership and separate cleanup authority. No claim is made that earlier UUID cleanup removed the default transport objects. Private logs and restricted-runtime receipts retain the failed attempt. Closure requires successful bounded rerun and disposition of residual objects.


## T12.0 two-process Developer evidence — 2026-10-30

The test executable now pre-generates Wolverine handlers in Static mode using only the approved package graph. Regenerate from `tests/Messaging.Durability.Tests` with `dotnet run -p:T12CodegenBootstrap=true -- codegen write`, then build normally; the bootstrap property excludes stale generated source only during regeneration. It does not bypass runtime tests. Native queue and envelope schemas are both explicitly UUID-scoped (see DRIFT-T12-001).

Real process probes verified normal delivery, producer crash before commit (no state/envelope), producer crash after commit before flush (outbox recovery), consumer crash before effect and after durable effect before ACK, restart, and different-envelope/same-logical-key dedup. Short fixture node-health/reassignment periods (1 s polling, 3 s stale timeout) are explicit; they are not production defaults. A loopback PostgreSQL wire proxy drops the server's actual COMMIT response: the client fails, while a new direct connection finds the committed logical key without replay.

Five rejection/retry cases passed before the later isolation/serializer changes: wrong case, tenant, schema version and expired deadline reach DLQ after one attempt with no logical effect; transient failure reaches DLQ after five attempts with measured 1/5/15/60 s delays. Current-content rerun remains required. Default inbox retention is explicitly 10 minutes; a separate shortened retention fixture must verify cleanup without manually deleting inbox rows. Closed fixture serialization rejects unknown fields (including synthetic secret fields), duplicate keys, wrong type, bodies over 16 KiB and depth over eight. These tests do not establish a trusted production service identity.

The corrected restricted-role probe starts Wolverine with AutoCreate.None, handles one synthetic message, denies DDL and leaves relation inventory unchanged. Exact role/schema/HBA cleanup passed. Private receipts/logs remain under `.amr-local/t12-design/`; the initial default-schema failure and residual-object debt are retained rather than erased.

Remaining acceptance: current-content fault/retry/serializer/retention results, consumer inbox/state/output transaction analysis, unknown-type quarantine behavior, final deterministic gates, residual-object disposition and complete-feature publication. Producer multi-context atomicity and synthetic effect dedup do not prove atomic production consumer state/inbox/output or distributed authorization. No runtime MSG/WFL/ControlWorker adoption or T12 completion is claimed.


### DRIFT-T12-001 cleanup disposition — 2026-10-30

NukeGeng separately authorized deletion of exactly the two T12 native queue tables and their dependent indexes. Read-only attribution found one technical DeliveryProbe matching the approved fixed case and an empty scheduled queue. With no active fixture children, cleanup acquired table locks in a bounded transaction and dropped the two exact tables without CASCADE. Verification confirms the schema was retained and has zero relations. No HBA change or other object deletion occurred. Private receipt: `residual-default-transport-cleanup-receipt.json`. Residual-object DEBT-T12-001 is closed for cleanup; schema isolation regression and corrected restricted-runtime evidence remain part of final PoC validation, not automatic T12/runtime acceptance.


## Bounded product-test timeout — 2026-10-30

T12.0's real serial crash/retry fixtures exposed the canonical product-test stage's fixed 300-second ceiling. `gates --product-test-timeout <seconds>` now permits an explicit integer 1..1800; the default stays 300, all other command limits stay 90, and timeout remains a failed gate. The receipt records the chosen bound as additive metadata; existing schemaVersion 1 receipts/checkpoints remain readable. No model routing, review trigger, human approval or gate-reuse rule changed. Regression cases verify a suite exceeding the default can finish under an explicit bounded budget, invalid/unbounded values execute nothing, and expiry still fails. Fourteen gate tests passed locally.


## Final local validation — 2026-10-30

Canonical `gates --base 69c5d86f3bc85a23636a475a8785543f1641df84 --product-test-timeout 600 --validation-context <private-nonsecret-epoch>` passed with stable source: docs, scope, 220 tooling tests, Clients pin metadata only, locked restore, Release build, serial Product tests and source mapping. Product result: 1,594 passed, zero failed, one existing T09 live Nomad test skipped; all 34 T12.0 tests passed with zero skips. No existing Keychain item, VM or real provider was accessed to replace the skipped test.

The full PoC implementation is locally validated. Hosted CI, exact PR review evidence and human merge remain separate. T12.1–T12.4/runtime adoption is still unapproved. Earlier partial/failing receipts remain retained, including default-schema escape, initial unknown-type fixture error, missing graph entry, missing synthetic fixture-root environment and the 300-second serial-suite timeout. The corrected final run used the approved isolated synthetic Keychain root, explicit bounded timeout and a rotated fixture epoch after interruption. Existing historical GOAL checkpoints were not rewritten or replayed. A pending bounded CLI plan is not represented as completed native execution for the user-authorized Medium session; actual coordinator/model/source/test receipts are retained separately.

## T12.1 — bounded MSG kernel implementation, 2026-10-31

FEAT-MSG-001 / MOD-MSG implements accepted ADR-0020/Durable Messaging v1: closed contracts/wire, public caller-owned native transaction staging with actual AUD, immutable receipts/reconciliation, native bounded recovery/capacity/retention and explicit closed diagnostic outputs. AUD receives only its approved guarded test seam. Package pins, architecture isolation and empty business catalog remain as designed; no Product API/worker activation, new architecture decision or production authority. The [owner feature](../features/messaging/features/durable-delivery.md) records current conformance and limits.

Canonical local gates passed220tooling and1,770product tests with0failures; one separately scoped optional live-Nomad test skipped. Actual synthetic DB/Keychain/native process evidence and isolated restricted startup cleanup are retained privately, with source-bound receipts and original failed checkpoints unchanged. Final documentation reconciliation must rerun current docs/scope/mapping/tooling and reuse unchanged product evidence only through the deterministic one-hour gate policy. Hosted CI/native PR review and human merge remain pending publication gates. Incremental public draft notes were consolidated here; their complete prior contents/hashes remain in the private pre-final snapshot alongside progress checkpoints.

## 2026-10-31 — PR23-MSG-BUDGET-001

Fixed cumulative MSG staging limits across caller transaction batches, incoming/outgoing persistence and replacement stagers. Count full native serialized bytes and retain reservations on possible partial writes; caller retains sole rollback/commit authority. Added four focused regressions after reproducing the bypass on the reviewed revision. No API/worker activation, dependency, schema migration or architecture decision changed.

Budget identity additionally verifies the server full transaction ID via `SELECT pg_current_xact_id()::text` on the exact caller transaction (five-second command bound). Npgsql can recycle a transaction object after completion; a genuinely new server root gets a fresh budget, while a previously staged old stager rejects a changed root. Missing identity fails before native staging. This metadata query neither commits nor opens another connection. A fifth regression covers reused provider identity; the existing real PostgreSQL lifecycle/watermark loops cover successive roots. See [PostgreSQL transaction ID functions](https://www.postgresql.org/docs/15/functions-info.html).

## 2026-10-31 — bounded T12.2–T12.4 Architect design, proposed

Added ADR-0021/0022/0023, WFL and worker-authority contracts, Vietnamese implementation plan, conformance matrix and operation runbook; linked the existing WFL owner and indexes. Proposes versioned durable workflow, exact distributed admission, least-privilege owner functions and independent-host qualification. No runtime/dependency/config/approval or infrastructure changes, no product test execution or AI review. Design acceptance and operational permission remain pending separately.

## T12.2–T12.4 scoped design accepted — 2026-10-31

NukeGeng accepted the exact ADR-0021/0022/0023 and companion contract/design/conformance/runbook package after all18 frozen proposal hashes matched. This supersedes the immediately preceding pending-acceptance wording only for that scoped design. No WFL/worker implementation, permission grant, consumer activation, remote qualification or operational authority is claimed. Developer starts12.2a (Domain/Contracts and pure tests) under an allowed native Developer profile; no repeat design approval or Sol review is needed for covered slices. SQL/fixture/host effects retain separate operation approvals; preserve existing checkpoints and user drafts.

## T12.2a structural foundation source — 2026-10-31

FEAT-WFL-001 owns the first pure Domain/Contracts identity/state/version implementation and WorkflowOrchestration.Tests, with BCL-only solution/architecture graph additions. Canonical spec/template, golden vectors and remaining12.2a work are pending; no database, permission activation, actual authority, evidence-based reconciliation or worker runtime is claimed by structural guards. Existing accepted contracts/ADRs are unchanged. Targeted validation evidence is private under .amr-local/t12-remaining-design/.

## T12.2a immutable specification source — 2026-10-31

Added immutable full resource/release/request binding, closed checkpoint template, strict bounded canonical storage reader/writer and SHA256 business hash. Independent fixed byte/hash vector and negative tests cover resource substitution, unsupported fields/versions/environments, duplicate/authority/secret fields, ordered steps/nulls, bad schedules/IDs/hashes, UTC normalization, version exhaustion and terminal/Unknown state guards. Code remains BCL-only with no HTTP/DB/worker activation. Full feature gates/publication are pending; no persistence or independent-host evidence is inferred from pure tests.

## T12.2b owner persistence increment — 2026-11-01

Added WFL EF/Npgsql model/offline schema artifacts, trusted-scope request/transition staging and initial custody guards under accepted ADR-0021. No product DB migration, permission grant, provider/worker activation, architecture change or merge. Actual new WFL fixture is gated on a separate operation manifest; broader T12 remains incomplete.

T12.2b synthetic PostgreSQL fixture is now owner-approved and passed with cleanup. Fixed CAS/history ordering using two stage saves in the same caller root, retaining the concurrency assertion and original failure evidence. Added checked offline revision1 SQL/hash manifest. No product DB or runtime activation occurred.

## PR25 initial custody race fix — 2026-11-01

Serialized initial custody against instance cancellation under the accepted lock order. Added deterministic two-root PostgreSQL regressions (including a stale tracked instance) and preserved pre-fix evidence. Same approved disposable schema; no new operational authority, permissions, runtime activation or migration.

## FEAT-WFL-001 / FEAT-MSG-001 — T12.2c root composition — 2026-11-01

Added inactive Host WFL/AUD/MSG caller-root composition, serialized lifecycle, one coordinator per real PostgreSQL transaction generation, exact owner operation/transition step publication, typed request codec/golden vectors and independent scoped WFL receipt observation. Native transport destinations and metadata export are normalized through the pinned public APIs. Existing pinned transitive locks and exact Host architecture assertions are synchronized; no version upgrade or runtime activation.

Three operation-approved C PostgreSQL fixtures pass with cleanup, including six staging-failure boundaries, shared ten-envelope/160KiB budgets, reproduced duplicate-coordinator refusal and later-root eligibility, publication/receipt conflict and old receipt refusal, lost-COMMIT exact reconciliation, AUD replay without a new commit and actual native receiver atomicity. Private evidence retains failed predecessors, exact approved queue SQL and current-source serial build. WF03's tested composition subset is distinct from successor restart/takeover, full owner commands, timers, distributed authority and independent-host work still pending under T12.2d/e–12.4. Full canonical gates and PR/CI/review remain exact-revision evidence. See [owner scope and mapping](../features/workflow-orchestration/features/durable-workflow.md).

## FEAT-WFL-001 — initial waiting-timer owner increment — 2026-11-01

Added pure due-wake/counter rules, BCL owner facts, caller-root waiting-timer staging and scoped100-row metadata discovery using the unchanged nine-table model/SQL. Current instance locking bypasses stale tracking; canonical step/order/hash/custody/CAS checks and immutable due/monotone counter guards preserve intent. Targeted26 and ordinary WFL99 tests passed. The separate exact-approved PostgreSQL timer fixture passed first execution, including rollback invisibility, duplicate/conflict/scope/order/custody/stale-CAS/cancellation and102-row discovery; namespace cleanup passed. No new technical debt; no production grant, route/consumer, migration or native worker activation. Pairing native wakes and remaining D/E/process/authority/independent-host qualification stay incomplete. See [owner scope](../features/workflow-orchestration/features/durable-workflow.md).

## FEAT-WFL-001 — PR27 timestamp precision correction

PR27-WFL-TIMESTAMP-001 reproduced valid seven-digit canonical timestamps being rejected after PostgreSQL microsecond reload. Timer owner date comparisons now use native parameterized equality/projection, preserving exact canonical JSON/hash rather than rounding them or adding tolerance. Existing approved real DB fixture passed fractional/pre-epoch/duplicate and adjacent-microsecond-denial regressions with cleanup; source-only reconciliation retains failed evidence and unchanged SQL/resources/128-instance cap. No accepted ADR, schema or authority change. Current-head CI/independent PR follow-up remain publication gates; unfinished D2 source is retained separately.

## T12.2d native wake preparation — in progress

FEAT-WFL-001 / MOD-WFL: restored retained D2 source separately from PR27 fix, repaired interrupted epoch-test arguments, added immutable descriptor/golden vector, inactive Host wire factory and additive offline revision2 model/artifact. Pure targeted tests pass; no new DB/host/provider operation, new dependency or ADR acceptance. D2 remains unfinished and unpublished.

## D2 initial root fixture preparation

FEAT-WFL-001 adds inactive initial timer dispatch staging and a compiled, operation-gated WFL/AUD/MSG fixture proposal. No database/host execution has occurred. Generic publication restrictions and original revision1 SQL remain unchanged; source and deterministic preparation are not completed D2.

## D2 initial root actual result and recovery continuation

FEAT-WFL-001: first approved D2 initial wake-root fixture passed with cleanup. Original manifest/167 hashes, approval and execution log remain private and immutable. Added a read-only wake receipt port for ongoing recovery implementation; actual qualification of later source and remaining lifecycle gates is separate.

## TimerDue receive path — implementation in progress

FEAT-WFL-001 adds inactive exact TimerDue delivery validation and root-bound pure WaitUntil completion, plus malformed/tampered delivery and no-autocommit tests. No new schema, actual listener/fixture execution or permission/ADR change.

## D2 paired-result/native receiver preparation

FEAT-WFL-001 adds closed TimerDue result DTO/codec, exact root result matching, independent golden/hash/negative tests and a test-only native receiver/profile. Metadata-only static code generation preserves the original C handler and adds the wake handler; no host/listener or database was started.

## D2 native receive/redelivery batch preparation

FEAT-WFL-001 prepares the bounded native receive/result/redelivery fixture and exact SQL export. The existing synthetic waiting-timer seeder now accepts an explicit fixture case while preserving its original default. No new DB/listener operation executed; earlier initial-producer approval/result remains scoped to its frozen input.

## D2 native receive/redelivery actual result

FEAT-WFL-001 native lifecycle batch passed first actual execution with sequential hosts, independent atomicity/result/receipt checks, identical-envelope no-repeat and verified cleanup. An empty approval-file preparation error was rejected before any execution intent/locator access; the empty predecessor receipt was retained and corrected under the same explicit owner authorization. No test assertion was removed.

## D2 combined recovery reader preparation

FEAT-WFL-001 adds a read-only multi-owner recovery observation reader and7 no-IO binding/closed-reader tests. Original native success/cleanup evidence remains frozen. Recorded a narrow clock-comparator clarification; no clock policy or public runtime activation was silently changed.

## D2 clarified clock and recovery observation progress

FEAT-WFL-001 records the owner clock clarification and implements latched UTC/monotonic/DB guards, descriptor-bound budgets and an optional checked timer-floor/precommit path.17 pure clock tests passed; no OS clock or DB operation occurred. D2-WFL-OBS-001 corrects missing-operation observations at older parent versions; its actual pre-commit regression is added to the pending fault fixture.

## D2 exact transaction provenance preparation

FEAT-WFL-001 adds opaque staged timer-root provenance and a read-only PostgreSQL transaction probe with classification/public-construction guards. No DB/process/role operation or new dependency occurred; actual fault qualification and cross-process provenance are pending.

### 2026-11-02 — FEAT-WFL-001 consolidated D2 fault fixture preparation

Added a guarded one-workflow/one-producer-host fixture for confirmed rollback, synthetic monotonic precommit expiry and actual COMMIT response loss, including independent transaction and WFL/MSG/AUD checks. Source and SQL export only pending fresh operation approval. No DB/credential/host operation performed during preparation; no ADR, permission, provider or Clients change.

### 2026-11-03 — FEAT-WFL-001 D2 fault fixture reconciliation

Retained failed attempt01 and independently verified cleanup. Fixed fixture timestamp reuse without weakening runtime clock checks. Corrected scheduler receipt observation ordering (`D2-WFL-OBS-002`) consistently with the general receipt reader: no descriptor means StillUnknown even at older parent; refresh parent before judging an observed descriptor. Existing schema/SQL/permission/architecture unchanged; revised fault binary remains unqualified until an explicitly approved execution.

### 2026-11-03 — FEAT-WFL-001 approved D2 fault v2 passed

Executed exactly owner-approved revised batch; real PostgreSQL root rollback, precommit budget and dropped COMMIT response assertions passed. Independent WFL/MSG/AUD observation never authorizes replay or reopens admission. Stopped the owned producer, removed only its disposable schema and independently verified absence. Preserved failed attempt01 and its approval/source hashes. No worker/process restart, new grants, provider/company/Clients operation or full D2 completion.

### 2026-11-03 — FEAT-WFL-001 native receiver COMMIT-response fault preparation

Added optional server-owned test hooks at the actual staged receiver root and a guarded new UUID fixture test for lost COMMIT response. Successful fixture behavior is unchanged without hooks; no Product runtime/DI, dependency, permission or wire alteration. Prepared SQL/export is no-IO; no new DB/native host operation until exact approval. Prior actual producer pass remains valid only for its frozen artifacts.

### 2026-11-03 — FEAT-WFL-001 approved native receiver fault passed

Executed the exact owner-approved receiver COMMIT-response-loss fixture once; all actual native transaction/inbox/WFL/AUD/MSG/result and closed-admission assertions passed. Sequential owned hosts stopped; removed only the disposable schema and independently verified absence. Preserved producer failure/pass receipts and frozen artifact boundaries. No production consumer activation/error-policy change, OS-process restart, provider/company/Clients operation or full D2 completion.

### 2026-11-03 — FEAT-WFL-001 durable cancellation-intent owner increment

Added immutable cancellation command binding, opt-in additive WFL revision3 intent history and caller-root-only staging. Current instance locking/CAS serializes intent with fresh transition/custody/waiting/wake decisions; terminal cancellation rejects unresolved owner facts. Pending/Reconciling retain their accepted graph state and Unknown remains unresolved. Added no-IO model/command/history tests and a guarded actual DB fixture proposal. No real migration, new dependency/ADR approval, public cancel API, production worker or provider/Clients change. Complete D2 recovery/successor/horizon/retention still pending.

The isolated WFL recovery reader now verifies original transaction identity before correlating receipts. Incomplete receipts keep the outcome unresolved. Targeted checks pass and updated database assertions await qualification.

WFL now prevents fresh creation from expired requests with missing receipts. The same change preserves original duplicate results and serializes transition receipt lookup with the instance lock.

Added an isolated WFL custody lease on a dedicated PostgreSQL session and verified contention, owned child exit and lock release in one separately approved PostgreSQL fixture.

Added read-only WFL/MSG/AUD observation for an exact disconnected aborted timer receiver, including cancellation-aware waiting state and explicit MSG exact-key absence. The observation does not stage a successor.

Timer transaction provenance now binds the staged audit and published envelope, plus the consumed envelope for receiver roots. Recovery rejects substituted evidence before reading PostgreSQL state.

Added an isolated MSG terminal metadata observer and prepared a 21-case UUID PostgreSQL fixture. Corrected the Host transport dependency found by architecture testing. The canonical run recorded missing fixture environment failures, and its original receipt is retained. Current local architecture tests pass; configured full Product validation remains outstanding.

Corrected the expired-delivery SQL fixture destination seed after the first positive case exposed a URI normalization mismatch. Runtime reader behavior is unchanged by this repair. Cleanup was independently verified.

The corrected v2 expired-delivery observation fixture passed all 21 PostgreSQL metadata cases. Schema removal was independently verified. The first failed seed attempt and its cleanup evidence remain preserved.

Added bounded successor binding validation and native Expired diagnostic classification with retained-wire matching. Prepared native expiry qualification using the existing transport profile; live execution remains gated by its operation manifest.

Qualified the actual native expired diagnostic path and added inactive successor owner/coordinator staging with current custody, terminal predecessor correlation, locked state revalidation and same-root history/publication. Prepared integrated PostgreSQL successor qualification.

Fixed native destination normalization shared by ingress and expiry observation after the first successor fixture timed out. Added explicit fixture DLQ behavior and a bounded diagnostic wait. Namespace cleanup was independently verified; original failure evidence is preserved.

Qualified integrated native-expiry timer successor v2, including root rollback/commit, cancellation/stale timer denial and duplicate/no-republication. Independent schema and advisory-key cleanup passed.

Prepared four actual-process WFL crash/recovery cases using isolated fixed UUID schemas and native reassignment. Source builds and metadata validation pass; no process crash operation was run without its new manifest approval.

Corrected the WF04 test-only recovery startup/polling cadence after a timeout at the original sixty-second case boundary. Added phase and count diagnostics for future recovery failures. Preserved the first failed batch and independent four-case cleanup evidence; actual v2 execution remains gated.

Qualified all four WF04 actual-process crash/recovery boundaries with native recovery and original identities. Independently verified all four namespaces, custody keys and child database sessions removed. Extended generic terminal transition protection to reject unresolved custody, unknown steps or published timers for Failed/Expired/Succeeded as well as Cancelled; new direct PostgreSQL regression assertions await qualification.

Added receiver-abort successor observation for exact expired Handled delivery evidence. Prepared a combined native successor, terminal guard and creation horizon fixture.

Qualified native DLQ and receiver-abort successor guards. Added the scoped and bounded workflow metadata owner projection for T12.2e.

### T12.2e workflow metadata and environment authority

Tightened the workflow metadata projection to require the exact owner project/environment. Added the four environment-scoped workflow pairs and current IAM eligibility facts under ADR-0021. This increment provides no default grants or public routes. Host command and disclosure qualification remain pending.

### T12.2e Host workflow disclosure

Added inactive Host composition for audited, caller-bound workflow metadata reads and tests of exact response handoff. No route or default policy is registered. Database-backed disclosure qualification remains open.

### T12.2e scoped cancellation owner transaction

Added the inactive workflow cancellation root path under ADR-0021. It binds the locked project/environment, mutation audit and clock floor to the intent/CAS transaction and preserves the publication rule for other owner branches.

### T12.2e cancellation transport isolation

Moved scoped cancellation into a separate WFL/AUD transaction with no Wolverine context. Added current-authority rechecks and audit substitution guards. Live fixture execution remains separately gated.

### T12.2e start eligibility

Added inactive Host composition for T12.2e start eligibility, reusing exact release and approval checks under ADR-0021. Creation, delegation and runtime command registration remain open.

### T12.2e scoped timer reconciliation evidence

Added closed selection and exact owner evidence verification for timer receiver reconciliation in isolated custody. No decision writer or runtime registration is added.

The isolated T12.2e cancellation transaction passed its separately approved PostgreSQL fixture. Cleanup was independently verified.

Added the workflow start retry fingerprint before server ID and timestamp allocation. Durable start receipts and activation remain pending.

Added the opt-in workflow start receipt owner model and staging store. This implements the approved retry identity at the persistence boundary. No runtime registration or migration was performed.

### T12.2e start validation

Qualified isolated start receipt persistence on PostgreSQL and added inactive Host request decoding. The first fixture attempt stopped before database access due to a runner variable mismatch. The approved corrected runner passed and cleanup was verified separately.

Added inactive Host start receipt composition with current admission callback, exact start audit/floor and initial checkpoint validation. Positive runtime registration remains gated by policy and IAM delegation.

Prepared the isolated paired WFL/AUD/MSG start root fixture with negative audit/publication and admission checks. Live execution awaits exact fixture operation approval.

### T12.2e start root verified — 2026-11-07

Qualified the isolated paired start root against PostgreSQL and a native producer with no listener. Verified exact negative cases, single committed owner/audit/publication result and independent cleanup.

### ADR-0024 accepted and Contracts implementation — 2026-11-07

Recorded exact owner acceptance and implemented workflow policy payload v2 parsing, canonical writing and action-qualified evaluation. Preserved v1 golden compatibility. Persistence and runtime wiring remain pending.

Implemented action-qualified PRJ binding ports and pinned IAM policy action/schema on publication under ADR-0024. Kept offline v1 publication explicitly scoped until the v2 manifest and database migration are qualified.

Implemented offline resource-policy manifest v2 with explicit action-qualified environment bindings and coordinator version/action matching. V1 canonical compatibility remains covered. Database adoption is pending.

Generated IAM and PRJ workflow policy constraint migrations under ADR-0024 and exported review SQL offline. Added checks-only migration regressions. No database was modified.

### ADR-0024 isolated owner upgrade fixture

Prepared a fresh-namespace IAM/PRJ upgrade fixture with v1 retention, four action bindings and transactional rollback. Offline SQL generation is covered locally. Live execution requires exact operation approval.

Qualified ADR-0024 IAM/PRJ owner upgrade and action-qualified binding on PostgreSQL in the approved disposable namespace. Verified cleanup independently.

### ADR-0024 Host policy composition

Implemented the concrete inactive action-specific workflow policy reader and bound its evidence into read audit/handoff. Added targeted owner/policy negative tests. Actual U/D transaction qualification and activation remain pending.

### T12.2e isolated read/AUD fixture

Prepared an operation-gated read/AUD fixture with real owner projection and audit transactions, synthetic current authority, independent pre-handoff audit observation and a policy-change denial. SQL export is offline; actual execution is pending approval.

Qualified isolated workflow metadata/AUD disclosure on PostgreSQL with synthetic current authority and an independent pre-handoff oracle. Verified cleanup separately.

Prepared persisted IAM/PRJ action policy invalidation for the workflow read/AUD fixture. No live operation or production writer mutation was performed during preparation.

Qualified workflow read/AUD with persisted IAM/PRJ policy and binding on PostgreSQL. Policy-head change after U denied handoff. Verified namespace cleanup independently.

Implemented combined local workflow command admission and connected it to the isolated cancellation transaction with session-bound actor and server-built audit. Runtime activation and worker delegation remain pending.

Added the immutable WFL operator reconciliation command binding and moved its closed decision vocabulary into WFL Domain. Durable operator receipt and audited transaction are pending.

## 2026-11-07 — T12.2e operator decision receipt preparation

FEAT-WFL-001 / MOD-WFL: add opt-in revision 5 operator receipt metadata, scoped idempotency/conflict checks, exact owner CAS and append-only command validation. Export additive offline SQL and hash manifest; preserve revisions 1–4. Build and 33 targeted tests pass. Host custody/authorization/AUD integration and live fixture qualification remain open; no DB operation, runtime activation, technology decision or ADR approval added.

### T12.2e operator receipt fixture qualification — 2026-11-07

The maintainer-approved frozen fixture for revision 5 passed on local `kordra_test`: owner CAS and receipt roll back together; commit persists version +1 and one receipt; retry returns the original; changed actor/hash, wrong tenant/project, denied evidence, stale expected version and repeated operation under another request fail without extra durable mutation. One live case passed without skip; its new UUID namespace was independently verified absent after cleanup. No runtime host or provider was started. This is owner-store qualification, not paired Host AUD/custody or concurrent-operator proof. The stable full gate run passed docs/scope/tooling/clients/restore/build/mapping, but product-test failed on 553 missing isolated-fixture locator/manifest configurations. Full completion remains blocked; targeted and live evidence do not override that gate.

### T12.2e paired operator reconciliation composition — 2026-11-07

FEAT-WFL-001 / MOD-WFL adds inactive Host `WorkflowReconciliationTransaction`: exact server owner/session selection, workflow.reconcile admission/policy, retained fixture custody, receipt/CAS + AUD/floor on one root, final authority/evidence checks, duplicate rollback and existing Unknown-commit classification. `WorkflowReconciliationTransactionTests` proves audit substitutions and missing custody reject before DB access; targeted Host/recovery/classification/architecture tests passed 40 cases without skips. `WorkflowReconciliationDatabaseTests` prepares real owner/AUD/lease atomicity with synthetic authority/evidence callbacks; export passes offline, live execution awaits exact new fixture approval. No API registration, delegation protocol, provider operation, architecture/ADR change or distributed-fencing claim follows. Real admitted paths and original timer-evidence integration remain pending.

The pre-commit guard checks admission/custody after asynchronous authority/evidence callbacks, and duplicate receipt return likewise checks after its authority callback. The unexecuted paired fixture proposal was superseded by v2 adding final-callback gate-closure rollback; target/SQL/key/budgets are unchanged. Current-source targeted checks passed 41 cases, no skips; live v2 remains pending operation approval.

## T12.2e reconciliation qualification and closed operator DTOs — 2026-11-08

FEAT-WFL-001 / MOD-WFL: approved frozen paired PostgreSQL v2 fixture passed WFL receipt/CAS + AUD/floor atomicity, late-revoke/evidence/gate-close rollback and duplicate without repeated AUD. Independent cleanup observed no namespace or custody lock. Synthetic callbacks do not establish actual session/grant or original timer-evidence integration. Subsequent inactive `WorkflowOperatorRequestParser` and `WorkflowOperatorRequestParserTests` add closed cancel/reconcile selections, trusted owner/actor binding and payload/precondition negative matrix; 56 targeted parser/admission/audit-guard/architecture cases pass without skips. No API activation, public ETag format, new dependency/ADR, provider operation or AI review. Historical v2 operation evidence is preserved and not reusable for a changed executable.

### T12.2e persisted session/grant fixture preparation — 2026-11-08

FEAT-WFL-001 / MOD-WFL adds `WorkflowPersistedAuthorityDatabaseTests` to qualify actual IAM current-session/principal, immutable role, TEN membership/grant and PRJ policy/scope reads for workflow admission, cancellation and audited read. It seeds synthetic persisted authority in one new UUID schema; invalidations are fixture updates, not proof of production writer-fence coverage. No login issuance/startup/real-account grant or runtime host is added. Offline build/export and current pure authority/policy regressions passed 49 cases; new live execution requires exact fixture operation approval. Actual timer-origin reconciliation, REL/APR start and T12.3/T12.4 remain open.

### Persisted-authority fixture seed correction — 2026-11-08

The first approved fixture attempt failed on the IAM required password_hash column while seeding the first synthetic principal, before current-authority assertions. Cleanup completed and an independent read-only connection verified namespace absence; failed evidence is preserved. The fixture now supplies an opaque synthetic password hash and explicit security/concurrency stamps required by the unchanged IAM model. An offline model-metadata regression checks every required principal field without database access. Fifty offline/export/authority/policy cases pass, zero skips. SQL/UUID/target/resource limits and scenarios remain unchanged; the changed executable awaits exact delta operation approval. This is a fixture correction, not a Product authentication change or evidence that the live authority test passed.

### Persisted-authority fixture v2 qualified — 2026-11-08

The exact owner-approved v2 executable passed one live test (5 seconds, no skips). It used real IAM current-session/principal and immutable-role readers, TEN current membership/grant resolution, PRJ owner/scope/binding and IAM policy readers. Each candidate initially admitted all four explicitly provisioned actions; current revoked/expired session, disabled principal, revoked/expired assignment and retired definition denied, and wrong tenant denied. An active session without membership/assignment could not acquire workflow.cancel. Actual admitted cancellation committed WFL intent with AUD/floor; actual persisted-authority read completed U/D, while a newer policy head published after U prevented disclosure. Final AUD counts matched the expected committed mutation and reads. Independent read-only cleanup confirmed the namespace absent. The failed v1 execution and its cleanup evidence are retained.

This verifies seeded synthetic persisted sessions and grants, not login issuance, enrollment, boot startup or real-account permission changes. Fixture invalidation updates are not production writer/fence evidence. The run did not execute a native host, provider or original timer reconciliation; REL/APR start and original-evidence reconcile integration plus T12.3/T12.4 remain open. The latest stable full gates passed docs/scope/tooling/clients/restore/build/mapping but product-test still failed with 553 missing isolated-fixture configuration errors. This targeted qualification does not override that failure or mark T12 complete.

### T12.2e original-evidence admitted reconciliation fixture preparation — 2026-11-08

FEAT-WFL-001 / MOD-WFL prepares `WorkflowReconciliationOriginDatabaseTests` plus a test-only persisted-authority adapter. It combines the existing native receiver COMMIT-response-loss boundary and original typed WFL/MSG/AUD evidence with actual session/role/TEN-grant/PRJ-policy admission and a retained quiesced fixture custody lease. It checks rejected evidence/result/rollback substitutions, one metadata receipt/AUD without message replay or reopening the worker gate, duplicate idempotency and post-revocation receipt denial. Two fixture hosts run sequentially, then both stop before administrative reconciliation. No Product runtime registration or dependency changes. Forty-one offline/export/recovery/audit-guard/classification/architecture cases pass; real execution requires exact new SQL/binary/host/custody operation approval and is not yet qualified.

### Admitted original committed-timer reconciliation qualified — 2026-11-08

The frozen owner-approved origin fixture passed one live test in 3 seconds with zero skips. Native producer and receiver ran sequentially; the actual receiver COMMIT response was lost, the original root was independently observed committed with its backend disconnected, and both hosts stopped before administrative custody. Actual persisted-session/role/TEN-grant/PRJ-policy admission and the typed original WFL/MSG/AUD evidence authorized one metadata decision (owner version 6 to 7). Substituted evidence/result and a rollback claim against that committed origin rejected without mutation. Duplicate returned its original receipt without another audit or publication; revoking the persisted session then denied receipt retrieval. Original native handler count remained one, native publication receipts did not grow, and the original Unknown worker gate stayed closed. A separate read-only connection verified namespace absence and advisory-key release after cleanup.

This qualifies the BindMatchingCommittedReceipt path with original evidence and current seeded persisted authority. A positive ConfirmKnownRollback decision, full current REL/APR start/root proof, remaining command recovery/concurrency acceptance and T12.3/T12.4 are not established by this case. Login issuance/startup, production invalidating writers/global fencing and provider operations remain outside its scope. Forty-one offline/export/recovery/guard/classification/architecture cases passed. Stable full gates still fail product-test on 553 missing fixture configurations; targeted qualification does not override that gate or complete T12.

### Known-rollback original-evidence fixture preparation — 2026-11-08

FEAT-WFL-001 / MOD-WFL adds a separately scoped rollback-origin integration case: fail receiver before actual COMMIT, deny a rollback inference while backend is unresolved, then require Aborted/disconnected origin plus exact absent completion effects before actual admitted ConfirmKnownRollback metadata. It preserves no replay/new publication, one metadata/AUD decision on duplicate, and denial after persisted-session revocation. Shared test authority uses closed case identities and separate EF schema models; both original-evidence classes serialize through the existing nonparallel Product collection. Forty-two offline/export/guard/recovery/classification/architecture tests pass, zero skips. The new live case remains pending exact schema/executable/native-host/custody approval; prior committed proof remains historical and is not replayed. Full start/recovery/concurrency/T12.3/T12.4 and global product gate requirements remain open.

### Actual admitted known-rollback original evidence qualified — 2026-11-08

The exact owner-approved rollback fixture passed one live test in 3 seconds with no skips. A synthetic receiver exception occurred after staging but before actual COMMIT; no receiver commit outcome was emitted. While the original backend was unresolved, the reader rejected an aborted-outcome claim. After both fixture hosts stopped, an independent reader confirmed Aborted/disconnected origin and exact absence of WFL/MSG/AUD completion effects. Actual persisted-session/role/TEN-grant/PRJ-policy admission plus dedicated custody then recorded ConfirmKnownRollback metadata once (parent version 5 to 6), without adding a completion transition, result publication or handler execution. A false committed claim and substituted evidence/result rejected; duplicate added no AUD/publication and persisted-session revocation denied receipt access. Independent read-only cleanup confirmed exact namespace absence and advisory-key release.

The 42 current offline/export/recovery/guard/classification/architecture cases also pass. This is metadata reconciliation of a known rolled-back owner root; it is not proof of native settlement, successor execution permission, OS-process crash handling or Product runtime activation. Full current REL/APR start, remaining command recovery/concurrency evidence, T12.3/T12.4 and applicable global gates remain required. No company/provider/Clients/Website operations, new dependency or ADR changes were introduced.

### Current start admission before allocation — 2026-11-08

FEAT-WFL-001 / MOD-WFL adds inactive `WorkflowStartAdmissionReader`/opaque evidence and trusted Host `IWorkflowStartEligibilityReader`. The real adapter binds installation plus exact selection; old/unbound eligibility cannot authorize start. Environment workflow.start policy now has a typed preallocation request scope and shares the existing policy evaluator, preserving the scoped-key-before-instance-allocation rule. The join matches workflow.start + release.read current subjects/grants, owner revisions/classification, approval/release/app/target and policy/binding digest. Stable command binding and original expiry caps survive refreshed observations; substituted or expired facts deny. Existing instance-based read/cancel/reconcile callers retain their scope behavior.

The start root admission guard checks closed state before and after awaiting authority both at staging and before COMMIT; actual gate-close-during-callback transaction proof remains to be added to the full start fixture. Seventy-seven targeted synthetic-eligibility/join/expiry/negative/parser/policy/architecture/classification/offline-export cases pass, no skips. This is composition evidence, not actual REL/APR/root/delegation or Product activation proof. No wire/persistence-schema/technology/ADR changes, migration, infrastructure effect, reviewer dispatch or Clients/Website changes.

### Retained admitted-start root binding — 2026-11-08

FEAT-WFL-001 / MOD-WFL implements inactive `WorkflowRootTransaction.StageAdmittedStartAsync`. One root operation guard spans current snapshot revalidation, lazy allocation and retaining the typed admission. It checks root installation/current session, derives the stable command, and binds a fresh spec to exact selected project/environment/release revision/hash plus admitted application/target/classification and creation window. The owner store also validates the canonical original against current owner binding on key retry without allocating a new spec or applying the fresh-creation clock window to historical data. It does not append a new mutation audit on duplicate.

`WorkflowStartAdmission.CreateMutationAudit` produces exact actor/resource/request/invocation/policy/assignment fields; the root rejects substituted invocation or policy/assignment revisions in addition to its existing command/spec audit checks. The existing generic isolated start seam remains for prior fixtures, with shared core logic and the same serial/root/Unknown semantics. No default WaitUntil schedule, delegation, API, consumer or new wire/persistence schema is introduced.

Current synthetic join/owner-binding/creation-window/audit-factory/parser/eligibility/policy/architecture/classification/offline-export tests pass 87 cases, no skips; owner-store/command regressions are run separately. These do not prove the new typed root against actual REL/APR/WFL/AUD/MSG on PostgreSQL. That integrated fixture, audit-substitution/late gate-close/duplicate concurrency and Unknown recovery qualification remain required. Existing frozen live receipts are historical and have not been replayed after source changes. ADR-0021/0024 remain unchanged.


### T12.2e integrated start fixture preparation — 2026-11-08

FEAT-WFL-001 / MOD-WFL: prepared isolated full-owner start fixture (IAM/TEN/PRJ/INV/ART/REL/APR plus WFL/AUD/MSG). Real captured approval evidence and current owner readers replace synthetic eligibility in this new live case. Export/policy tests perform no IO; operation approval and live evidence remain required. No architecture/contract change.


### T12.2e start fixture seed correction — 2026-11-08

FEAT-WFL-001 / MOD-WFL: first integrated start fixture failed at missing enlisted policy-owner transaction; exact schema cleanup independently verified. The test helper now enlists the initial IAM/TEN/PRJ seed and commits before independent authority reads. No Product source/contract/ADR/SQL changes; revised executable remains pending exact delta operation approval, with historical failure preserved.


### T12.2e live start evidence and fault preparation — 2026-11-08

FEAT-WFL-001 / MOD-WFL: approved start fixture v2 passed one live case (6s, no skips), including concrete persisted owner eligibility, typed owner/audit binding and nonallocating duplicate; independent namespace cleanup verified. Prepared a separate five-cycle test-only fault batch for late gate closure, same-key uniqueness contention with explicit retry, and actual Unknown COMMIT-response loss. Historical failed attempt01 and successful attempt02 remain immutable. No Product runtime/contract/ADR changes; fault batch has no operation authority yet.


### T12.2e start fault evidence and metadata command preparation — 2026-11-08

FEAT-WFL-001 / MOD-WFL: the approved five-cycle real-owner start-fault batch passed in 7s, no skips; each lifecycle cleaned and independent final namespace absence verified. Added pending two-schema cancel/reconcile metadata-root COMMIT-loss fixture with actual persisted authority and independent receipt/AUD/floor observations. Reconcile evidence callback is explicitly synthetic; original-evidence qualification remains separate. Shared test authority helper now accepts only cancel/reconcile action selections, preserving reconcile as default. No Product runtime/contract schema/dependency/ADR changes.


### T12.2e metadata evidence and disposable regression preparation — 2026-11-08

FEAT-WFL-001: approved two-schema cancel/reconcile metadata COMMIT-loss batch passed (2s, no skips), including actual current authority, Unknown/null result, closed gates, independent exact receipts/AUD/floor and cleanup/key release. Read-only regression catalog/history preflight found existing app data and two pending migrations; owner chose a separate disposable target. Added test-only manifest-bound profile/parser negatives and offline pending-policy SQL export. ADR-0025 proposes explicit test-target threading; no runtime guard expansion or DB creation/migration/reset is performed or approved.


### ADR-0025 core test-target integration — 2026-11-08

ADR-0025 exact scoped design accepted by NukeGeng. Added explicit disposable-test string/enlisted entries in nine owner factories, AUD shared/isolated/offline test enlistment, opt-in IAM/TEN/offline-policy adapters and catalog floor writer, plus WFL/MSG contexts, root creation, opaque origin/probe and dedicated custody/recovery selections. Default/runtime selection remains fixed; no environment/AppContext activation. Custody/origin selection retains exact profile to prevent cross-database same-case reuse. 131 targeted offline/guard/model/classification tests passed; actual new-DB root/native qualification is pending. No database/role/HBA/merge operations performed or authorized.

### ADR-0025 integration — metadata and owner compositions (2026-11-08)

Added explicit disposable cancel/reconcile admitted and metadata seams using shared existing implementations, exact custody realm, and WFL/AUD root selection. Added explicit ART/REL/APR and catalog owner transaction selections plus actual AUD factory selections. Default constructors and targets remain distinct; no global opt-in. Targeted profile/default/expiry/audit-substitution tests pass; current disposable DB/host qualification and full regression remain pending. No DB creation or old app writes were performed.

### ADR-0025 offline regression integration — 2026-11-08

Added explicit disposable policy/credential/artifact-recovery coordinator paths and custody-bound AUD receipt/read/write factories. Kept default parser/canonical vectors; new test-only policy manifests hash actual target/role. Prepared a test-only all-or-none runner descriptor loader, not yet full-suite wiring. Targeted offline tests only; no existing app writes or new database operations.

### ADR-0025 actual suite composition — 2026-11-08

Wired captured test selection into AUD regression/options/transactions; IAM HTTP and tenant/catalog composition; REL/APR persistence; credential commands; ART persistence/registration/recovery and REL transaction/HTTP fixtures. Added explicit profile variants for REL/APR U/D/read transaction boundaries while preserving default constructors. Pool-exhaustion tests retain an explicitly bounded one-connection pool, and fault wrappers retain their injected native adapter. No DB operation or complete-suite acceptance is claimed; native/isolated fixtures remain to integrate.

### ADR-0025 native/isolated regression composition — 2026-11-08

Added test-only bridges to actual WFL/AUD/MSG implementations, including revisions 1–5, native receive roots, receipts/journals, probes, custody/recovery and isolated IAM audit reads. Added exact role/case disposable selection to the durability fixture while preserving default guards. Kept offline SQL exports independent and restored pure guard tests to direct default entry points. No DB, HBA/role, host or process-crash operations were performed; offline selection tests are not live conformance or final gate acceptance.

ADR-0025 fixture integration now includes catalog and policy fault paths, REL/APR persistence races and stopped receipt recovery. The changes are verified offline. Disposable DB execution remains pending.

### T12.2 disposable live validation findings — 2026-11-10

FEAT-AUD-001 and FEAT-MSG-001 propagate the selected disposable target through standalone AUD append/lookup and the MSG capacity check for a new caller-owned publication. The approved v2 owner batch recorded 33 passed and 6 failed AUD cases. The native batch recorded one wake-root failure. Both cleaned up their exact disposable databases. Later cases did not run. Revised binaries require their own operation manifest before live validation.

The T12.2 disposable v3 batch passed AUD 39/39, TEN 48/48 and PRJ 77/77. APR passed 27/28 before the batch stopped. Native wake root and redelivery passed; the producer fault case stopped at the test-only COMMIT injector. Both exact databases were removed and independently observed absent. The remaining-case follow-up selects disposable APR/REL enlisted test options and applies the exact profile to the fault injector.

The approved v4 follow-up passed 54 live tests across APR, REL and the three remaining WFL/MSG native methods. Both disposable databases and the three native case namespaces were independently verified absent after cleanup. The final combined T12.2 gate remains open.

T12.2 baseline preparation aligns MSG process and IAM HTTP test composition with the explicit disposable target and prepares the full-solution fixture inputs offline. No regression operation was run under the new manifest.

The first configured T12.2 full regression exposed disposable ART/SEC/IAM target and fixture setup errors, seven missing MSG purpose declarations and stale OpenAPI source hashes. The revised source and local runner address those identified paths. Release build, focused offline checks and both operation cleanup observations are recorded in checkpoint 60. Revised live outcomes remain pending.

The approved targeted follow-up passed all 102 cases across ART, SEC, IAM and MSG, including the seven native MSG methods. Cleanup verified the disposable database was absent and no new Keychain fixture file remained.

The T12.2 opt-in follow-up corrected five fixture and test-selection failures. All five now have targeted PostgreSQL passes and verified disposable cleanup. The full AMR gate from checkpoint 62 predates these fixes.

## PR29 round-1 review fixes — 2026-11-12

FEAT-WFL-001 / FEAT-IAM-001 / FEAT-PRJ-001: fixed the three Codex P2 findings on `fd56a6e`. Workflow metadata and successor staging now compare persisted timestamps through PostgreSQL parameters (PR29-WFL-TIMESTAMP-002). The legacy isolated read coordinator writes its IAM floor to the case schema (PR29-IAM-FLOOR-001). Environment creation accepts only schema-1 `target.read` policies at admission and precommit (PR29-PRJ-POLICY-001). No schema, wire, permission or ADR change; no new technical debt. Approved disposable DB batches show fail-before on `4e604d6` and pass-after on `6e69670` with verified cleanup; a misplaced new oracle was corrected in `6e69670`. The legacy no-profile floor branch and current-head CI remain pending.

## FEAT-WFL-001 — 12.2f WF01 reauthorization, WFL part — 2026-11-12

Implements the approved option B: reauthorization command/rules, schema revision 6 for `authority_bindings`, owner binding store, closure of the generic `BlockedAuthority → Running` path, and an inactive Host transaction behind an IAM-owned delegation port with no production implementation. No route, consumer or permission activation; no ADR change. Disposable PostgreSQL case and full AMR gate passed on `0b3abd3`. IAM delegation/epoch and end-to-end reauthorization remain T12.3.

## FEAT-WFL-001 — PR32 round-1 review fix — 2026-11-12

Reauthorization coordinator now serializes on the owner instance lock before the receipt check and delegation reissue, and rolls back the whole root on a duplicate staging result (Codex P2 on `5af3839`). Offline regression added; the extended PostgreSQL race case passed on its owner-approved disposable run on `44a8102` (2026-11-13). No contract, schema or ADR change.

## FEAT-IAM-001 / FEAT-WFL-001 / FEAT-AUD-001 — 12.3a owner function/ACL PoC — 2026-11-14

Owner-approved design ([12.3a scope](t12-3a-owner-function-poc-scope.vi.md), D1–D6). Adds reviewed SECURITY DEFINER artifacts for IAM (fence, permit, floor), WFL (`stage_transition`, worker kind `admit`) and AUD (permit-bound append), exact grants for least-privilege worker/API logins, inactive caller-root adapters and tests. ADR-0022 gate 12.3a passed on actual PostgreSQL with run-scoped roles; no runtime registration, route, consumer, production migration or role. No ADR or contract change.

Full AMR gate (approved disposable batch, head `576b841`, base `79f3228`): `local_status: passed` — docs, scope, unit, clients, restore, build, product-test (2,467 passed / 0 failed / 28 expected operation-gated skips) and mapping; database cleanup verified. A first gate packet on the same head failed only its expected-skip comparison (it omitted the two operation-gated DB cases, each passed in its own approved batch); all checks and tests had passed.

PR #33 round-1 fix (Codex P2, PR33-POC-CLOCK-001): the gated case's permit seed sampled `clock_timestamp()` twice, so `expires_at - issued_at` could exceed `ck_permits_ttl` (2 s). Fixed in `20d8381` with one clock sample (`OwnerFunctionPoc.PermitSeedSql`) and the offline regression `PermitSeedSamplesTheClockOnceAndStaysWithinTheTtlCheck`; the approved disposable run on `20d8381` passed with database and role cleanup verified. No SQL artifact or owner function change.

## FEAT-IAM-001 / FEAT-WFL-001 — 12.3b IAM workflow authority — 2026-11-15

Owner-approved design ([12.3b scope](t12-3b-iam-authority-scope.vi.md), D1–D6). IAM v2 replacement baseline (service registry, delegations, per-attempt permits, owner functions), WFL revision 7 (generation-1 binding at start) and owner functions v2 (current generation only), Host authority-start root, production delegation reissuer and inactive permit issuer, offline and operation-gated tests. Additive optional fields on `WorkflowStartEligibility`, `WorkflowReadPolicy`, `WorkflowDelegationReissueRequest` and `WorkflowDelegationReference`. No route, RPC, consumer, DI registration, production migration or role; no ADR change.

PostgreSQL: both cases passed on their first owner-approved disposable run on `7e113d0` (database and five run roles cleaned up and verified). Full AMR gate on `f16f35f` (base `f7dd783`): `local_status: passed`, 2,483 passed / 0 failed / 30 expected operation-gated skips; an earlier gate on `7e113d0` failed only the runner-only `WorkflowModelFixtureSelectionTests` selection check (revision 7 newly valid), fixed in `f16f35f`.

## FEAT-WFL-001 / FEAT-IAM-001 — PR34 round-1 fixes — 2026-11-16

PR #34 round-1 fix (Codex P2, PR34-WFL-ORIGINAL-001): generation 1 could have been appended to an already persisted Pending/version-1 workflow outside its atomic start. The start root now creates the IAM delegation after allocating the specification and before the creation save (`WorkflowStartStore.StageAsync` authority overload), and `WorkflowStore.StageCreationAsync` saves WFL generation 1 together with the new owner; the save guard requires the owner entry to be `Added` in the same save and the separate `StageOriginalAsync` entry point is removed. Regression: `GenerationOneNeverAttachesToAnAlreadyPersistedOwner`. Hosted CI also exposed a time-zone-dependent offline assertion in `WorkflowDelegationEvidenceTests` (local UTC+7 hid it); it now uses an explicit non-UTC offset and passes under `TZ=UTC`.

Evidence for the PR34 fixes on `97a1478`: both PostgreSQL cases passed on an owner-approved disposable run (database and five run roles cleaned up and verified); full AMR gate `local_status: passed`, 2,484 passed / 0 failed / 30 expected operation-gated skips.

## FEAT-IAM-001 / FEAT-IAM-002 — 12.3c-1 IAM writers join the authority fence — 2026-11-17

Owner-approved design ([12.3c scope](t12-3c-writer-coverage-scope.vi.md), D1–D7; first of three PRs). IAM fence port with explicit `Inactive` default and enforced PostgreSQL implementation; the nine IAM invalidating writers lock before reading facts and advance the epoch only for authority changes; writer registry fence coverage and activation guard. No runtime behavior change while `Inactive`; no ADR or contract change. Evidence: offline `AuthorityFenceTests`; PostgreSQL `AuthorityFenceIamWriterDatabaseTests` passed on `e666b37` (owner-approved disposable batch, cleanup verified); full AMR gate `local_status: passed` on `e666b37` (base `8eb4db0`).

PR #35 round-1 fix (Codex P2, PR35-IAM-FENCE-TIME-001): eight fenced IAM writers read trusted time before waiting on the fence, so a session that expired during the wait could still be accepted by logout, logout-all or password change. All nine now read it right after the fence (`LocalAuthenticationService`); no contract or design change. Regression: case (d) of `AuthorityFenceIamWriterDatabaseTests` (the session expires while the writer is observed waiting → refused, nothing commits, epoch unchanged). Evidence on `d8d9b91`: the PostgreSQL race case passed on an owner-approved disposable batch (database and run roles cleaned up and verified); full AMR gate `local_status: passed`, 2,489 passed / 0 failed / 31 expected operation-gated skips.

## FEAT-TEN-001 / FEAT-PRJ-001 / FEAT-INV-001 / FEAT-IAM-001 — 12.3c-2 TEN, catalog and resource-policy writers join the authority fence — 2026-11-17

Owner-approved design ([12.3c scope](t12-3c-writer-coverage-scope.vi.md), D1–D7; second of three PRs). The four TEN writers, the catalog coordinator (catalog/target mutations and environment v2) and the offline resource-policy coordinator take the IAM fence port, lock it right after their root begins (subject/tenant checks that preceded the root now run under it) and advance the epoch once with every committed change; replay, denial and conflict leave it. Registry race scenarios for the seven writers and a shared PostgreSQL race harness. No runtime behavior change while `Inactive`; no ADR or contract change. Evidence: offline `AuthorityFenceTests`; PostgreSQL `AuthorityFenceTenantCatalogWriterDatabaseTests` passed on `af8b1b0` (owner-approved disposable batch, cleanup verified); full AMR gate `local_status: passed` on `af8b1b0` (stacked base `94ab25d`).

## FEAT-SEC-001 / FEAT-APR-001 / FEAT-APR-002 / FEAT-REL-001 / FEAT-WFL-001 / FEAT-IAM-001 — 12.3c-3 remaining writers join the authority fence — 2026-11-18

Owner-approved design ([12.3c scope](t12-3c-writer-coverage-scope.vi.md), D1–D7; third of three PRs). The offline credential and approval-policy coordinators and the release and approval transactions lock the IAM fence right after their root begins, read trusted time after the wait and advance the epoch once per commit. The 12.3b reissue, revoke and service-manifest functions enter the writer registry; the reissuer now locks the fence before its fact reads. Installation restore is an `OperationOnly` registry operation that keeps activation blocked until its runbook step is accepted (D6, `[NEEDS-DECISION]`). DRIFT-T12-002 records that WF01 reauthorization advances the epoch under the read admission lease. Codex finding PR37-SEC-REGISTRY-FENCE-001: the artifact-registry credential writer is registered as `sec.registry-binding` without a race scenario, so activation stays blocked until the owner decides its inventory scope (owner chose to block activation, 2026-11-20). No runtime behavior change while `Inactive`; no ADR or contract change. Evidence: offline `AuthorityFenceTests` and `RaceInputsParseWithoutDatabaseAccess`; PostgreSQL `AuthorityFenceRemainingWriterDatabaseTests` passed on `108fabe` (owner-approved disposable batch, cleanup verified); the first two approved batches failed on test-input defects, also with cleanup verified (`2f09f22`: the project-scoped target lacked a project-level `target.read` binding; `b5f7a14`: the test's Staging approval policy allowed unattested provenance); product code is unchanged. Full AMR gate `local_status: passed` on `a92b286` (stacked base `e240c23`); the first gate on `108fabe` failed only on the stale release-approval-v1 OpenAPI source pin for `ApprovalMutationTransaction.cs`, refreshed in `a92b286` (no wire change). After the PR37-SEC-REGISTRY-FENCE-001 fix the full gate passed again on `1bb0aeb` (2,494 passed / 0 failed / 33 expected operation-gated skips).

## FEAT-IAM-001 / FEAT-WFL-001 — 12.3d-1 pinned permits and the offline service CLI — 2026-11-27

Owner-approved design ([12.3d scope](t12-3d-internal-permit-scope.vi.md), D1–D11; first of two PRs). IAM artifact v3 pins every permit to the presented worker certificate SPKI and checks it under the fence (`KD024 pin_not_current`), and grants `apply_service_manifest` only to the NOLOGIN role `kordra_iam_service_admin`. The offline `service inspect|apply|spki` command applies service manifests with their AUD intent and clock floor on the IAM root and joins the writer registry as `iam.service-cli`. The 12.3b/12.3c tests move to v3. No runtime behavior change while inactive; no ADR or contract content change. Evidence: offline `OwnerFunctionV3ArtifactTests`, `ServiceManifestCommandTests` and `AuthorityFenceTests`; PostgreSQL `AuthorityFenceServiceCliDatabaseTests` and the 12.3b/12.3c tests on v3 passed on `73d85a2` (owner-approved disposable batches, cleanup verified); the first approved packet set stopped at role creation before any test because the private runner still required five run roles, also with cleanup verified; product code is unchanged. Full AMR gate `local_status: passed` on `73d85a2` (base `75f5cf1`; 2,505 passed / 0 failed / 34 expected operation-gated skips). PR #39 Codex P2 follow-up (`2026-12-31`): `LocalServiceCommand.RunAsync` now executes `service inspect` before constructing `LocalAuthenticationService` or calling `InitializeOfflineClockAsync`, keeping manifest inspection independent of database availability (`ServiceInspectRunsWithoutDatabaseOrClockAccess`).

## FEAT-IAM-001 / FEAT-IAM-002 / FEAT-WFL-001 / FEAT-INV-001 / FEAT-AMR-001 / FEAT-CLIENTS-001 — Project review remediation (`fix/review-remediation`) — 2026-12-25

Remediated verified findings from the `origin/main@75f5cf1` full project review without altering accepted ADRs, public wire contracts or `clients/` submodule contents:
- **Security/CI dependency blocker (`FIND-01`):** bumped `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and aligned `Microsoft.EntityFrameworkCore*` pins/lockfiles + `ArchitectureTests.cs` from `10.0.11` to `10.0.16`, resolving `GHSA-fq9x-gv3c-8fxr` (`NU1903`) and `GHSA-47j5-f64q-w7xc` (`NU1902`).
- **IAM SQL & fence invariants (`FIND-02`, `FIND-03`, `FIND-05`):** updated `iam_workflow.advance_floor` to lock the persisted floor row and reject `> 1s` server/caller clock regression with `KD008` (Worker Authority v1); updated `iam_workflow.apply_service_manifest` to block `retire` from downgrading `revoked` or bumping epoch on no-op retire/revoke and allow per-generation `login_name` rotation on re-bootstrap (updated `iam-workflow-authority-v2.manifest.json` SHA-256 and `OwnerFunctionV2ArtifactTests`); moved `LocalAuthenticationService.InitializeBootAsync` clock-floor adoption after `AcquireFenceAsync` and gated `DisableOfflineAsync` epoch advance on actual state/session change (12.3c D1/D2).
- **WFL operator mutations & Nomad transport (`FIND-04`, `FIND-07b`):** switched `WorkflowReauthorizationTransaction`, `WorkflowCancellationTransaction` and `WorkflowReconciliationTransaction` (`ExecuteAdmittedCoreAsync`) to `admission.AcquireWriteAsync` (remediating `DRIFT-T12-002` in code) and replaced EF read-then-insert on `wfl.clock_floor` with atomic monotonic upsert `WorkflowRootTransaction.StageMonotonicClockFloorAsync`; added `ZeroMemory` buffer scrubbing and post-connect `RemoteEndPoint` validation to `NomadReadOnlyTransport` (+ refreshed `nomad-workloads-v1.openapi.json` source hash pin).
- **Tooling & docs sync (`FIND-06`, `FIND-08`):** removed obsolete clean `.claude/worktrees/project-review-718b49`, excluded `.claude` from `doccheck.py`, `amr.py` and `.gitignore` with unit regression in `test_submodule_boundary.py`; synchronized `docs/README.md`, `docs/decisions/README.md`, `docs/product/roadmap.md`, `docs/engineering/architecture-drift.md`, `docs/engineering/technical-debt.md`, `docs/engineering/traceability.md` and all 14 mapped owner feature specs. Operation-gated disposable PostgreSQL re-verification remains pending owner approval.

Owner-approved design ([12.3d scope](t12-3d-internal-permit-scope.vi.md), D1–D11; first of two PRs). IAM artifact v3 pins every permit to the presented worker certificate SPKI and checks it under the fence (`KD024 pin_not_current`), and grants `apply_service_manifest` only to the NOLOGIN role `kordra_iam_service_admin`. The offline `service inspect|apply|spki` command applies service manifests with their AUD intent and clock floor on the IAM root and joins the writer registry as `iam.service-cli`. The 12.3b/12.3c tests move to v3. No runtime behavior change while inactive; no ADR or contract content change. Evidence: offline `OwnerFunctionV3ArtifactTests`, `ServiceManifestCommandTests` and `AuthorityFenceTests`; PostgreSQL `AuthorityFenceServiceCliDatabaseTests` and the 12.3b/12.3c tests on v3 passed on `73d85a2` (owner-approved disposable batches, cleanup verified); the first approved packet set stopped at role creation before any test because the private runner still required five run roles, also with cleanup verified; product code is unchanged. Full AMR gate `local_status: passed` on `73d85a2` (base `75f5cf1`; 2,505 passed / 0 failed / 34 expected operation-gated skips).

## FEAT-IAM-001 / FEAT-WFL-001 / FEAT-AUD-001 — 12.3d-2 internal mTLS admission listener, permit RPC and worker client — 2026-11-27

Owner-approved design ([12.3d scope](t12-3d-internal-permit-scope.vi.md), second of two PRs). The owner decided on 2026-11-27 that the D1 TLS floor is 1.2 with 1.3 negotiated when both sides support it, after Kestrel on the macOS pilot host proved unable to serve TLS 1.3. The changes:
- **Listener:** a separate Kestrel listener on one explicit address requires a client certificate. The certificate is validated offline against the installation CA (direct leaf, clientAuth, strong key, exactly one installation service URI SAN), in the handshake and on every request. The listener serves only the admission and readiness endpoints, rejects cookies and bearer headers, and bounds admissions to 16 running plus 16 queued within 2 s.
- **Permit root:** it takes the admission read lease, the fence, the exact WFL specification and the current owner facts through the issuer, then stages a `workflow.permit` AUD intent and the IAM floor on the same root. Denials are not audited.
- **Worker side:** an inactive credential loader with private-file checks, and a client that trusts the CA plus the pinned server and fails closed.
- **Inactive:** no runtime composition builds any of this, and a guard test forbids it.

No ADR or contract content change.

## FEAT-SEC-001 / FEAT-IAM-001 — Close 12.3c activation blockers (`sec.registry-binding` & D6 restore) — 2026-12-31

Per owner decisions on `2026-12-31` ([12.3c scope](t12-3c-writer-coverage-scope.vi.md), [backup-restore-runbook.md](../operations/backup-restore-runbook.md)):
- `OfflineRegistryCredentialCoordinator` now locks `IAuthorityFence` (default `Inactive`) before tenant/project/binding reads and advances the installation authority epoch once per committed bind/rotate/revoke (`sec.registry-binding`), with exact replays answered before the root begins. Added offline `AuthorityFenceTests` assertions and the operation-gated `"sec.registry-binding"` PostgreSQL race scenario in `AuthorityFenceRemainingWriterDatabaseTests`.
- Accepted the D6 `installation.restore` offline epoch-advance runbook step (`Kordra.Api service inspect|apply` with API and Worker stopped before restart) and marked `installation.restore` `RunbookStepAccepted = true` in `AuthorityWriterRegistry.Operations`.
- `AuthorityWriterRegistry.RequireEnforcedCoverage()` now passes; runtime activation remains gated on 12.3e/f and owner-approved PostgreSQL batches.

## FEAT-WFL-001 / FEAT-MSG-001 — 12.3e Kordra.ControlWorker executable and CAP01 admission reservation ledger — 2026-12-31

Implemented under accepted [ADR-0022](../decisions/0022-controlworker-authority.md), [Worker Authority v1](../contracts/worker-authority-v1.md) and [t12-remaining-design.vi.md](t12-remaining-design.vi.md) without modifying accepted ADRs or contracts:
- **CAP01 MSG ledger (`PublicationReservationLedger.cs`):** additive `msg.admission_budget` / `msg.publication_reservations` SQL & least-privilege ACL (`msg-reservation-v1`), hard logical caps (1,000 unsettled publications / 32 MiB serialized bytes), duplicate idempotency, hash-conflict rejection, Unknown budget retention and fail-closed `<= 5 s` storage-health gate.
- **`Kordra.ControlWorker` executable:** strict private `ControlWorkerManifest` (0700/0600, remote PostgreSQL `SslMode=VerifyFull`, pinned SQL hashes, pilot limits), exclusive OS `WorkerCustodyLock`, `WorkerCustodyCoordinator` (`consumerConcurrency = 1`, `maxQueuedReceives <= 16`, bounded `<= 10 s` drain, permanent Unknown-commit latch), fail-closed `WorkerReadinessGate`, mTLS `WorkflowAdmissionClient.CheckReadyAsync`, `WorkerTransitionExecutor` + `PostgresWorkerTransitionRootExecutor` (mTLS permit outside DB tx → single `READ COMMITTED` root calling IAM/WFL/AUD owner function ports), and read-only `WorkerMetadataInspector`.
- **Architecture & evidence:** added `Kordra.ControlWorker` and `ControlWorker.Tests` to `Kordra.slnx`, enforced zero provider/Keychain/`Kordra.Api` isolation in `ArchitectureTests` and `OwnerFunctionPocArtifactTests`. Verified offline (`ControlWorker.Tests` 10/10 passed, `ArchitectureTests` + `OwnerFunctionPocArtifactTests` + `InternalAdmissionListenerTests` 24/24 passed). Live PostgreSQL and two-process activation remain gated on 12.3f and owner-approved batches.

## FEAT-WFL-001 — 12.3f workflow HTTP endpoints, activation gate and two-process conformance — 2026-12-31

Implemented under accepted [ADR-0021](../decisions/0021-durable-workflow-persistence.md), [ADR-0022](../decisions/0022-controlworker-authority.md) and [Durable Workflow v1](../contracts/durable-workflow-v1.md):
- Added `WorkflowHttpEndpoints.cs` mapping all five accepted workflow routes (`POST /api/v1/environments/{environment}/workflows`, `GET /api/v1/workflows/{workflow}`, `POST /api/v1/workflows/{workflow}/cancel`, `POST /api/v1/workflows/{workflow}/reconciliation-decisions`, `POST /api/v1/workflows/{workflow}/reauthorizations`) guarded by `AuthorityWriterRegistry.RequireEnforcedCoverage()`, authenticated session, CSRF, `Idempotency-Key`, strong `If-Match` ETag (`WorkflowEtag`), `Cache-Control: no-store` and opaque `operationId` on `commit_unknown`, plus `WorkflowActivationGate.cs` and `docs/contracts/openapi/durable-workflow-v1.openapi.json`.
- Verified offline and across two processes: `WorkflowHttpEndpointTests` (activation gate, all 5 HTTP routes negative/positive matrix, live loopback mTLS issuer outage/restart recovery) and `TwoProcessControlWorkerTests` (actual two-OS-process `Kordra.ControlWorker.dll` manifest check, silent-start refusal and split-brain custody lock rejection). Default local-pilot remains inactive; live PostgreSQL and off-Mac T12.4 remain operation-gated.
