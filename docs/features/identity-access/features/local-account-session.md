---
id: FEAT-IAM-002
status: accepted
owner: NukeGeng
last_reviewed: 2026-12-31
module_id: MOD-IAM
feature_id: FEAT-IAM-002
phase: Foundation / M1-A
source_paths: [".github/workflows/product-ci.yml", "Kordra.slnx", "src/BuildingBlocks/Security/FairAsyncReaderWriterAdmissionGate.cs", "src/BuildingBlocks/Security/Kordra.BuildingBlocks.Security.csproj", "src/BuildingBlocks/Security/packages.lock.json", "src/Host/Kordra.Api/Audit/IdentityAccessAuditTransactionAdapter.cs", "src/Host/Kordra.Api/Kordra.Api.csproj", "src/Host/Kordra.Api/Hosting/LocalApiHost.cs", "src/Host/Kordra.Api/Endpoints/LocalAuthenticationEndpoints.cs", "src/Host/Kordra.Api/OfflineAdministration/Identity/LocalIdentityAdminCommand.cs", "src/Host/Kordra.Api/Hosting/LocalPilotHostOptions.cs", "src/Host/Kordra.Api/Program.cs", "src/Host/Kordra.Api/packages.lock.json", "src/Host/Kordra.DbMigrator/AuditComplianceMigrationCommand.cs", "src/Host/Kordra.DbMigrator/IdentityAccessMigrationCommand.cs", "src/Host/Kordra.DbMigrator/Kordra.DbMigrator.csproj", "src/Host/Kordra.DbMigrator/MigrationInstallationCustody.cs", "src/Host/Kordra.DbMigrator/Program.cs", "src/Host/Kordra.DbMigrator/packages.lock.json", "src/Modules/IdentityAccess/Authentication/IAuditTransactionFactory.cs", "src/Modules/IdentityAccess/Authentication/LocalAuthenticationModels.cs", "src/Modules/IdentityAccess/Authentication/LocalAuthenticationService.cs", "src/Modules/IdentityAccess/Authentication/LocalAuthorityFacts.cs", "src/Modules/IdentityAccess/Authentication/LocalPasswordPolicy.cs", "src/Modules/IdentityAccess/Authentication/LocalSessionAdmission.cs", "src/Modules/IdentityAccess/Infrastructure/AuthorityClockFloorStore.cs", "src/Modules/IdentityAccess/Infrastructure/IdentityAccessDbContextFactory.cs", "src/Modules/IdentityAccess/Infrastructure/KordraAuthenticationCommand.cs", "src/Modules/IdentityAccess/Infrastructure/KordraAuthorityClockFloor.cs", "src/Modules/IdentityAccess/Infrastructure/KordraIdentityDbContext.cs", "src/Modules/IdentityAccess/Infrastructure/KordraIdentityUser.cs", "src/Modules/IdentityAccess/Infrastructure/KordraSession.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/20261022074434_AddAuthorityClockFloor.Designer.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/20261022074434_AddAuthorityClockFloor.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/AddAuthenticationCommands.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/InitialIdentityPersistence.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/KordraIdentityDbContextModelSnapshot.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/RestrictIdentityMigrationHistory.cs", "src/Modules/IdentityAccess/Kordra.Modules.IdentityAccess.csproj", "src/Modules/IdentityAccess/packages.lock.json"]
test_paths: ["tests/InfrastructureInventory.Bootstrap.Tests/ProductPostgreSqlFixtureSelectionTests.cs", "tests/Shared/ProductPostgreSqlFixtureSelection.cs", "tests/InfrastructureInventory.Bootstrap.Tests/DisposableAuditAdapterTests.cs", "tests/InfrastructureInventory.Bootstrap.Tests/DisposableDatabaseFactoryTests.cs", "tests/IdentityAccess.Tests/AuthorityClockRecoveryTests.cs", "tests/IdentityAccess.Tests/CurrentAuthorityHttpTests.cs", "tests/IdentityAccess.Tests/FairAsyncReaderWriterAdmissionGateTests.cs", "tests/IdentityAccess.Tests/IdentityAccess.Tests.csproj", "tests/IdentityAccess.Tests/IdentityAccessAuthenticationServiceTests.cs", "tests/IdentityAccess.Tests/IdentityAccessPersistenceTests.cs", "tests/IdentityAccess.Tests/InstallationCustodyTests.cs", "tests/IdentityAccess.Tests/LocalAccountAdministrationTests.cs", "tests/IdentityAccess.Tests/LocalAuthenticationHttpTests.cs", "tests/IdentityAccess.Tests/LocalAuthenticationTestHost.cs", "tests/IdentityAccess.Tests/TestDatabaseConfiguration.cs", "tests/IdentityAccess.Tests/packages.lock.json"]
planned_source_paths: ["src/BuildingBlocks/Security/Kordra.BuildingBlocks.Security.csproj", "src/BuildingBlocks/Security/FairAsyncReaderWriterAdmissionGate.cs", "src/Modules/IdentityAccess/Authentication/IAuditTransactionFactory.cs", "src/Modules/IdentityAccess/Authentication/LocalAuthenticationService.cs", "src/Modules/IdentityAccess/Authentication/LocalAccountAdministration.cs", "src/Modules/IdentityAccess/Authentication/LocalPasswordPolicy.cs", "src/Modules/IdentityAccess/Infrastructure/KordraAuthenticationCommand.cs", "src/Modules/IdentityAccess/Infrastructure/Migrations/AddAuthenticationCommands.cs", "src/Host/Kordra.Api/Audit/IdentityAccessAuditTransactionAdapter.cs", "src/Host/Kordra.Api/Hosting/LocalPilotHostOptions.cs", "src/Host/Kordra.Api/Endpoints/LocalAuthenticationEndpoints.cs", "src/Host/Kordra.Api/OfflineAdministration/Identity/LocalIdentityAdminCommand.cs"]
planned_test_paths: ["tests/IdentityAccess.Tests/FairAsyncReaderWriterAdmissionGateTests.cs", "tests/IdentityAccess.Tests/IdentityAccessAuthenticationServiceTests.cs", "tests/IdentityAccess.Tests/LocalAuthenticationHttpTests.cs", "tests/IdentityAccess.Tests/LocalAccountAdministrationTests.cs", "tests/IdentityAccess.Tests/LocalAuthenticationTestHost.cs"]
planned_doc_paths: ["docs/features/identity-access/features/local-account-session.md", "docs/contracts/fixtures/local-authentication-v1.http.json", "docs/contracts/error-codes.md", "docs/engineering/traceability.md", "docs/engineering/change-history.md", "docs/product/roadmap.md"]
---

# FEAT-IAM-002 — Local accounts and revocable browser sessions

## User story / outcome

Actor: local User; trusted LocalMaintainer for offline enrollment/recovery. A user can authenticate, inspect their own identity, change their password and end sessions. Login grants no tenant, target or platform authority. MOD-IAM owns accounts, credential hashes and sessions. The [delivery design](../../../architecture/control-plane-delivery-design.md) places this feature before the management/inventory/release milestones.

## Pre-conditions

ADR-0012 and the authentication v1 contract are accepted for implementation under Foundation T01–T07. Audit foundation and isolated migration validation must be available before successful login/session mutations. The maintainer supplies local database/TLS configuration through private locators, not source/docs or an AI-generated default password. Actor identity and project storage are distinct concerns.

## Business rules and invariants

- A unique normalized account identifier maps to exactly one principal; identifiers are not tenant membership. Account state is Active or Disabled; temporary login lockout is separate and does not grant/revoke entitlements.
- Use framework hashing/verification and rehash-on-login; no reversible password storage, homemade hashing or role-name authorization.
- A successful credential check creates a fresh random session reference and immutable absolute expiry. Every protected request resolves current active principal/session and the boot generation. Cookie claims do not carry authoritative roles, grants or tenant scope.
- Authentication endpoints cannot create or assign tenant/platform grants. Additional users and recovery are offline trusted-local operations for this first increment. No public registration, email recovery, OIDC, service account or Agent identity is adopted.
- Password change/recovery and principal disable revoke all existing sessions atomically with the account revision update and audit. Logout revokes the current session; logout-all revokes all sessions belonging to the caller. Login rechecks the principal revision before session commit, closing the password-change/disable race.

## Main flow

1. Maintainer runs reviewed migrations and offline enrollment with API stopped; hidden input is validated and hashed. Enrollment produces a safe principal reference and audit, not a tenant grant.
2. Browser obtains an antiforgery request token over the allowed HTTPS origin, then submits credentials with the required header.
3. IAM performs bounded credential checks, current-state validation and durable session/audit commit before issuing the cookie. Audit/DB uncertainty issues no cookie.
4. `/auth/me` resolves the current principal/session, returns bounded identity/session metadata and no cross-tenant resources.
5. Logout/password change revokes authority through the same ordered mutation boundary as protected resource access. Browser clears the cookie after confirmed revocation; if the outcome is unknown, client-side clearing does not claim server revocation succeeded.

## Alternative & failure flow

Unknown user, wrong password, disabled principal and active lockout use the same safe credential-error response. Missing/expired/revoked/tampered session gives 401 on self endpoints. DB/audit failure gives a bounded unavailable result without signing in. CSRF/origin/Host rejection occurs before credential/session mutation. Startup invalidates prior boot sessions before admitting pilot traffic. Crash after session commit but before cookie leaves an expiring undisclosed session, not a recovered cookie; replaying a login requires a fresh credential check. Offline recovery is audited and requires API shutdown; it never silently activates a disabled account.

## Authorization / tenant-scope review

| Operation | Actor / authority | Tenant and disclosure boundary |
|---|---|---|
| Login | Anonymous credential claimant + antiforgery/origin policy | No tenant resource lookup or entitlement; generic failure |
| Me, logout, logout-all, change password | Current authenticated principal/session; self-only action | Subject resolved from session, never a body principal ID; password change also verifies current password |
| Enroll/recover/disable | Explicit offline LocalMaintainer, local lock, private DB authority | Separate audited founding/recovery authority, no HTTP route or implicit platform/tenant grant |

Self-service authentication actions use subject ownership, not fabricated resource permission keys. Business endpoints continue to require catalog permission and trusted scope through FEAT-IAM-001.

## Commands, APIs, data and migration

The authentication contract owns `/api/v1/auth/*`, request/response shapes, v1 compatibility and numeric limits. IAM owns Identity account data plus `iam_sessions`; AUD owns audit records. Migrations are additive/offline with reviewed rollback. Offline account enrollment is not a message event; no candidate event is published until its owner/consumer is adopted in the message catalog. Credentials, full cookies, CSRF tokens and password hashes are never API/audit fields.

## Idempotency, timeouts, audit and metrics

Logout is idempotent for a known valid self context; ordinary replay after the cookie is no longer valid may return 401 and never resurrects it. Password changes use a command ID/body binding without storing raw password or a password-derived fingerprint in the idempotency table; retries resolve their recorded nonsecret command identity or require reauthentication. Offline enrollment is unique by normalized account identifier and provisioning manifest hash. Login is rate-limited and is not blindly retried by UI. Record safe success/denial/revocation/startup-generation events and bounded counts/latencies; username and principal identifiers are not unrestricted metric labels.

## Negative & recovery scenarios

Unknown account, credential stuffing, body subject substitution, cookie fixation/tampering, cross-origin and missing antiforgery requests, disabled principal, expiry equality, concurrent password-change/login, repeated logout, revoke/me interleavings, DB/audit ACK loss, restart, unavailable clock and safe logging. Wrong-tenant access is tested in the consumer and must remain denied regardless of a valid session. Expired deployment approval, worker crash and unknown Agent outcome have no deployment consumer here; applicable session/DB crashes are tested and the broader cases stay assigned to execution features.

## Acceptance criteria

| ID | Given / when | Then |
|---|---|---|
| AUTH-01 | Empty isolated IAM store; maintainer enrolls twice/concurrently | One principal for the normalized identifier; no default tenant/platform grant; conflict is safe and audited |
| AUTH-02 | Valid account and allowed origin; login then me | Fresh protected cookie, authoritative self identity and no role/tenant authority in claims |
| AUTH-03 | Unknown/wrong/disabled/locked account; repeated login | Uniform safe credential failure and enforced finite rate/lockout behavior |
| AUTH-04 | Missing CSRF, hostile Origin/Host, malformed body or oversized password | Rejected before mutation; no secret or account-existence response |
| AUTH-05 | Logout/password change/disable races a protected self operation | Current revoked authority cannot admit a new operation; password change cannot be undone by stale login |
| AUTH-06 | Audit/session commit has rejection/timeout/unknown outcome | No success cookie; reconcile recorded outcome without assuming success or replaying mutation |
| AUTH-07 | Restart the API with existing accounts/sessions | Account persists; prior cookie/session denies; new login succeeds; startup revocation is evidenced |
| AUTH-08 | Recover account offline, or replay a recovery command | API must be stopped; one auditable result; old sessions stay revoked; no plaintext credential output |
| AUTH-09 | Consumer requests another tenant/target using a valid session | FEAT-IAM-001 still denies; login has not bypassed inventory bootstrap |

## Source & test traceability

T01 implements the exact IAM persistence model, additive migration/snapshot, local role-checked DbContext factory, and separate offline IAM migrator listed in `source_paths`. The schema is `app`; IAM tables use the `iam_` prefix and contain no tenant, assignment, or audit-owned records. `Kordra.Api` remains unchanged and does not reference IAM persistence or the migrator. The migration rollback path refuses to drop account/session data.

`IdentityAccessPersistenceTests.cs` maps the allowed local database target, IAM-only model, API/migrator assembly boundary, role separation, isolated PostgreSQL round trip, and a read-only privilege probe for the runtime role. Locked restore and Release build passed with zero warnings/errors; the 16 IAM tests passed against the isolated `kordra_test` database, including the runtime-role catalog probe. The round-trip test applies the additive migration and uses a transaction with synthetic rows; it never resets the database. `dotnet-ef migrations has-pending-model-changes` found no unscaffolded model changes. The full local AMR gates also passed: 159 tooling tests, 48 Artifact tests, 85 Inventory Bootstrap tests, 16 IAM tests, strict docs, scope, and source mapping. This is local source/test evidence, not hosted CI. The original attempted native T01 checkpoint remains failed and unreplayed; the separate [T01 evidence-recovery successor](../../../engineering/traceability.md#feat-iam-002-t01-persistence--current-implementation-evidence-2026-10-20) is completed from exact current artifacts and gate evidence. Login/session behavior, audit writes, tenant/project/target ownership, authorization, and positive inventory remain unimplemented and out of T01 scope. Relevant [Luna tasks T01–T03](../../../engineering/luna-implementation-handoff.md) retain their dependency order.

The T01 follow-up adds a model-only regression for the exact IAM entity/column allowlist and ignored Identity fields, bringing the suite to 17 cases. Missing private database locators fail explicitly rather than using an unsupported dynamic-skip marker under xUnit 2.9; database and runtime-privilege verification remain mandatory. The maintainer requested direct continuation with `gpt-6.1-sol/low` for this task only. Current deterministic results are retained separately from the historical failed native checkpoints; this does not change AMR routing, contracts, production behavior or dependency scope.

## Open decisions, ADR and debt

ADR-0012 is the concrete first implementation decision. No additional provider/library is left for Luna to invent. Package incompatibility, an unproved session/audit race or unsupported local HTTPS/key behavior blocks the affected task with evidence. Multi-host identity, persistent sessions across restart, public recovery and production MFA are later explicitly designed scope; this feature cannot establish production readiness. No existing debt is closed by this design.


## Review commit boundaries — T01 and T02

T01 adds only IAM principal/session persistence, the explicit IAM migration command and its 17 tests. Product CI provisions a disposable PostgreSQL 15 fixture with separate synthetic roles/databases; trust authentication is restricted to that ephemeral runner service, bound to loopback, and requires no committed password or developer credential. Local tests retain the private locator and exact-target guards. Hosted CI execution remains pending until the commits are pushed.

T02 adds the independent AUD migration command and project reference to the shared migrator while preserving IAM command/model ownership. The API remains without an IAM/AUD runtime dependency. Source commits are separated by their independently validated project graphs; broader authentication behavior starts at T03.

## PR #9 correction — IAM migration-history ACL

PR9-IAM-HISTORY-001 addresses inherited runtime DML grants on `app.iam_ef_migrations_history`. A new additive corrective migration revokes all table privileges from PUBLIC and `kordra_app`, including databases that already applied the initial migration. IAM account/session data, the migration owner and authentication v1 semantics are unchanged. The regression recreates leaked ACLs inside a rolled-back isolated-test transaction, executes the corrective migration SQL, checks all seven table privileges, verifies owner access and repeated migration application. This is a scoped correction under ADR-0012, not a new permission model or production migration.

## T03 local authentication — current implementation evidence, 2026-10-21

T03 implements the accepted local-authentication-v1 slice: explicit HTTPS loopback local-pilot profile; local enrollment/recovery/disable while the API is stopped and the installation lock is held; login, CSRF, self identity, logout, logout-all and password change; boot-scoped protected cookies; server-side session checks; bounded login/body/deadline controls; and IAM/AUD writes through the enlisted transaction adapter. The health-only default API profile remains separate. Authentication creates no tenant/platform grants, no inventory route was enabled, and no production/runtime database was migrated.

The [HTTP fixture](../../../contracts/fixtures/local-authentication-v1.http.json) records route, field and safe response shapes without storing credential, cookie or CSRF values. The local-authentication additions to the [error catalog](../../../contracts/error-codes.md#accepted-local-authentication-v1-http-additions) document the actual public error mapping.

The implementation-focused run passed 34/34 tests with no skips, including PostgreSQL-backed IAM/AUD behavior on isolated `kordra_test`, HTTPS loopback rejection paths, local password/denylist policy and fair admission behavior. The maintainer then explicitly authorized the bounded runtime-role probe. Using the local-only ignored credential file solely to supply the process environment, `Runtime_role_has_no_database_or_schema_DDL_privileges` passed 1/1 against `127.0.0.1:5432/kordra` as `kordra_app`; the test sets a read-only transaction and queries database/schema privileges. The credential was not printed, persisted to the repository or included in evidence, and no DDL, DML or migration was run against `kordra`.

The combined development worktree passed all 8 deterministic gates, including 224 product tests with zero skips and 205 tooling tests. The tooling count includes separate uncommitted AMR work and is not attributed to this feature commit. Validation of the isolated PR commit is reported separately in PR evidence. The private T03 checkpoint remains `in_progress`: a protected-content mismatch predates the owner-document reconciliation, and its original task/preparation/baseline and execution evidence were preserved. Publishing the feature does not fabricate checkpoint completion, provider review, production readiness or merge approval.

### PR #10 scoped corrective acceptance — 2026-10-22

FEAT-IAM-002 / MOD-IAM owns these six provider findings at reviewed SHA `79a6ee72af8f0240c941074e183f0ca1a284309b`. The authorized correction preserves ADR-0012, self-only authenticated actors, no tenant/platform grants and existing v1 APIs. Required regressions: exact subject/action command replay after reauthentication without a second mutation; conflicting subject/action key reuse; unknown commit closes current and queued admissions until restart; no more than 16 active readers with writer preference; database-side nondecreasing session activity; best-effort denial recording under a dedicated 100 ms budget with unchanged credential denial; installed TLS requires machine trust, server-auth EKU and localhost SAN. A trusted synthetic CA is confined to test-local chain policy and never installed in the OS. Source/test ownership remains the existing authentication service, shared gate, host options and IAM test files. Findings stay unresolved until executable evidence confirms their corrections; no additional AI review or infrastructure operation is authorized by this note.

### PR #10 local correction evidence

The six corrective paths are implemented in the existing owner files. Initial focused verification passed all 72 IAM cases (52 existing + 20 new), zero skips, build with zero warnings/errors. Before the fixes, the new reader-cap regression failed and the two HTTP replay regressions reproduced 409/401 instead of 204. The corrected PostgreSQL race test pauses the older activity UPDATE until the newer UPDATE completes. Lost-ACK tests actually commit IAM/AUD state, substitute Unknown, then assert that new session admissions and offline mutations fail closed until restart. Certificate fixtures test trusted-local-chain success plus untrusted root, client-only/missing EKU, CN-only, wrong SAN, expired and missing-private-key rejection; a fixture CA is never installed into the OS trust store. Two further replay cases cover restart; final full gates are recorded separately against the current source identity.

Operational limitation: unresolved commits close authority admission for the lifetime of the API process. Stop the affected pilot, inspect nonsecret command/AUD evidence under existing offline authority, and settle the recorded outcome before treating it as success. Normal restart still invalidates old sessions before serving requests; fresh authentication may look up the same subject/action command key. Do not retry a mutation with a new key merely to hide an unknown outcome. No live runtime migration, trust-store installation, new ADR, provider review round or human merge approval occurred here. These are local corrections awaiting publication; GitHub review threads and the historical checkpoint remain separate evidence.

### AMR checkpoint reconciliation — 2026-10-22

The owner-authorized AMR repair reconciled the historical T03 attempt without replay: its state is now failed with no active coordinator task, an exact private prior-checkpoint snapshot, original preparation/execution evidence and all six provider findings retained. This bookkeeping state does not supersede Product implementation or PR review. The six T03 corrective paths were published separately in PR #10 at `fcad37f28c468c02805916252f785eec1d559f92`; exact staged-tree gates passed with 246 Product tests and 168 tooling tests, zero skips. Independent follow-up and human merge remain separate. AMR changes do not alter this feature's accepted contracts or runtime behavior.
### PR10-AUDIT-SETUP-001 — bounded setup failure correction

FEAT-IAM-002 / MOD-IAM; affected actor: anonymous login claimant; scope: local authentication/admission, no tenant grant. Finding [4343938059](https://github.com/NukeGeng/KORDRA/pull/10#discussion_r4343938059) distinguishes audit context setup from the commit-capable protocol. Required regression: cancellation at the denial's 100 ms budget, or another setup exception before protocol handoff, returns the safe denial without closing existing/future authority admissions. No commit callback may run in that failure path. Conversely a commit outcome reported Unknown or an exception after handing work to the commit-capable protocol must retain the fail-closed fence. Accepted ADR-0012 and the v1 contract semantics remain unchanged; tests use only the existing isolated PostgreSQL and loopback HTTPS fixture.

## T04 shared-owner integration — 2026-10-22

The existing IAM context/snapshot now includes IAM-owned role-definition revisions for FEAT-IAM-001; its new Contracts dependency exposes the existing trusted UTC method through IAuthorityClock without changing authentication timing/session rules. Shared solution/API/DbMigrator lock graphs include the accepted TEN persistence owner and host-only AUD enlistment adapter. IdentityAccessPersistenceTests includes the additional owned model; original credential/session assertions remain. Runtime migrations/provisioning were not executed. See the T04 owner records in authorize-resource.md and TEN membership-lifecycle.md; authentication success still grants no membership or tenant access.

## T04 shared PostgreSQL fixture scheduling — 2026-10-22

The canonical Product CI and existing amr.py deterministic gate now pass MSBuild -m:1 to the solution test command, so separate Product test projects run sequentially. AUD saturation tests deliberately acquire ACCESS EXCLUSIVE on the shared isolated aud_intents table; running new TEN fixture provisioning concurrently produced legitimate bounded unavailable results. Project serialization preserves every assertion, timeout, failure fixture and test count, and changes no product runtime or AMR routing/review/checkpoint policy. No Website process, service or test is involved.

## T05 shared-owner integration — 2026-10-22

T05 adds approved PRJ/INV persistence and Host-only transaction composition to shared solution/API/DbMigrator lock graphs. No authentication/session/clock or IAM model changes. Actual T05 fixture authority resolves existing IAM/TEN grants; production authorization adapters/HTTP remain T06.

## T06 implementation evidence — 2026-10-23

T06 extends the accepted clock/session technical seam: IAM exposes fresh session facts under already-held admission, durably advances its per-installation UTC floor in audited transactions and checks rollback at boot/offline clock initialization. Test-host restarts preserve installation identity while boot generation changes. Installed runtime/offline custody cannot be reused across modes or after disposal; migration executable and policy/account commands share the API canonical OS lock. Authentication routes retain their accepted five-second/8 KiB bounds; the two scoped business paths use admission-v1 ten-second/128 KiB bounds. Existing login/session/CSRF behavior is preserved, with current session validated again at protected U/D. New policy and owner-query behavior is owned by FEAT-IAM-001, not a claim that login grants target access. Test evidence and hosted review remain separate; no real installed configuration or database was changed by these tests.


### T07 bounded-read consumer acknowledgment — 2026-10-23

The existing real session/cookie and trusted subject feed T07 HTTPS tests. LocalAuthenticationTestHost gains a test-only service override for the controlled INV reader and audit probe; Product authentication/configuration remains unchanged. Shared Host composition and the actual-owner HTTP fixture are mapped here; the new adapter/probe paths belong to [FEAT-INV-001](../../infrastructure-inventory/features/register-target.md). T07 keeps the existing seven-field metadata v1 wire shape.


### Proposed T08 credential dependency — 2026-10-23

The owner-requested [Credential boundary v1](../../../contracts/credential-boundary-v1.md) and [ADR-0015](../../../decisions/0015-credential-boundary-preparation.md) define a pending SEC dependency/C-consumption supplement and its actual consumers. Existing accepted behavior/source mappings remain unchanged until exact approval and implementation. T07 metadata-only U/D is not treated as credential-use proof; existing AUD v1 stages and metadata wire shape stay stable in the proposal. See the contract for compatibility, owner boundaries and planned acceptance; no provider call or test completion is claimed here.


### T08 shared implementation consumer — 2026-10-24

Accepted ADR-0015 adds the SEC owner runtime/Contracts/test graph and scoped Host/offline migration composition. The existing source/test mappings above cover the shared solution, authority/HTTP/audit/architecture consumers changed in the same increment. [FEAT-SEC-001](../../connection-secrets/features/secret-binding.md#t08-local-implementation--2026-10-24) owns exact new paths and local evidence. IAM neutral dependencies/current C intent do not add a circular SEC runtime edge; AUD keeps v1 stages/schema, metadata wire v1 and existing role permissions remain unchanged. Synthetic fixture/native proof does not authorize provider network access or change this module's business ownership.

## T09 Nomad opt-in composition — 2026-10-24

Accepted ADR-0017 adds optional private Nomad trust/helper fields to the stopped-installation local-pilot profile. The immutable registry, broker and guarded endpoint are registered only when the complete validated group exists; absent configuration leaves the route disabled. Authentication/session/permission semantics, installation lock and boot invalidation remain unchanged. Test project compilation reuses shared TLS/native fixture declarations for the isolated personal-lab case. No credential is imported at startup, and no login/DB migration or Website service is changed.

## T09.1 Kubernetes composition compatibility — 2026-10-24

Accepted ADR-0016 now has an independent configured INV consumer/registry/route. The shared Host dependency reader validates either registered provider’s exact installation/tenant/target/scope/digest while retaining the original SEC snapshot digest and existing U/C/D. Installed configuration may enable Kubernetes, Nomad or both; metadata/default behavior, owner permissions, helper fencing, accepted ADRs and historical checkpoints are preserved. Synthetic current-owner conformance and final source-bound gates are recorded separately; no live Kubernetes/company permission or merge authority is inferred.

## T10.1a shared graph consumer — 2026-10-25

Accepted ADR-0018 adds ART Contracts/runtime/tests to the root solution and ART to the existing offline DbMigrator. This owner’s shared solution/migrator/test lockfile and architecture checks acknowledge only those exact additive project edges. Existing IAM/TEN/INV behavior, role definitions, target policies, credentials, serialized hashes and routes remain unchanged; no artifact permission/endpoint is enabled by this graph increment. ART owns source/SQL acceptance in FEAT-ART-001. Relevant lockfile changes add only the ART project dependency closure at approved EF 10.0.11/Npgsql 10.0.3 pins; no provider, company or production access.

## T10.1b technical capacity consumer — 2026-10-25

Accepted ADR-0018 extracts protected invocation capacity into existing Security; target/inventory and later artifact consumers share the original sixteen slots per fair gate. Self/authentication admission, fair reader/writer behavior, audit fencing and boot/session rules are unchanged. Mixed saturation and idempotent lease disposal tests pass; no artifact authority is carried in a cookie or session claim. The new project-fact resolver is not a standalone registration permit or an enabled HTTP endpoint.

## T11.0 shared solution/architecture acknowledgment — 2026-10-27

The accepted ADR-0005 T11.0 adds a BCL-only ApprovalGovernance Domain project and its test project to Kordra.slnx and the actual architecture graph. Existing feature behavior, permissions, schema and API are unchanged by this shared graph update. APR policy persistence, commands and complete feature validation remain in progress.

## T11.1 shared graph acknowledgment — 2026-10-27

The accepted ADR-0005 Release slice adds a BCL-only REL Domain and test project to the solution and architecture graph. This does not alter this owner’s runtime behavior or authorize a release. Full REL feature implementation remains in progress.


### Shared solution integration — T12.0 (2026-10-30)

The shared `Kordra.slnx` adds only the test-owned Messaging.Durability.Tests compatibility/fault spike accepted by [ADR-0019](../../../decisions/0019-durable-transport-workflow-bootstrap.md). This feature's production source, package pins, contracts, permission model and owner persistence remain unchanged. New messaging evidence belongs to FEAT-MSG-001 and does not establish runtime messaging adoption for this owner.


### T12.1 shared solution/architecture integration — 2026-10-30

The accepted ADR-0020 MSG Contracts/Infrastructure library and test harness are added to the shared solution. ArchitectureTests enforces MSG Contracts BCL-only and Infrastructure's exact two Wolverine pins plus Contracts reference, with no owner runtime/Host edge. This feature's runtime/authorization/package pins are unchanged. MSG harness still needs explicit approved disposable fixture manifest; no production consumer/activation follows from solution inclusion.

## T12.2a shared graph integration — 2026-11-01

The shared solution/architecture graph adds only WFL BCL Domain/Contracts and pure tests under accepted ADR-0021. This owner's project edges, package pins, contracts and runtime behavior are unchanged. The shared guard retains existing invariants and explicitly checks the added WFL boundaries. Owner implementation/authority claims remain as previously evidenced; WFL persistence/worker activation is not included.

## T12.2b shared architecture registration — 2026-11-01

The co-owned solution/architecture test now includes WFL Infrastructure → its own Domain/Contracts, with the existing approved EF Relational10.0.11 / Npgsql EF10.0.3 pins under ADR-0021. No dependency or runtime behavior of this feature changed; WFL persistence evidence remains owned by FEAT-WFL-001 and does not activate a worker or grant authority.

## T12.2c shared composition registration — 2026-11-01

Accepted ADR-0021/0022 covers the inactive Host composition dependency on existing WFL and MSG owner adapters. Shared XML/package-lock tests now include those edges and the WFL commit/codec tests. No route, consumer, current-authority bypass or behavior of this owner feature was activated; actual WFL/AUD/MSG transaction qualification remains FEAT-WFL-001 work in progress.

### Shared admission state for T12.2e

The shared gate exposes its latched closed state for the inactive workflow disclosure path to check before commit and handoff. Authentication/session flows and gate scheduling behavior are unchanged.

### ADR-0024 shared IAM model snapshot

The shared IAM snapshot includes the workflow policy constraint expansion. Authentication/session tables and behavior are preserved. Offline migration generation performs no database writes.


### ADR-0025 explicit disposable test selection — 2026-11-08

Exact scoped ADR-0025 is owner-accepted. The owning factory adds separate disposable-test options/enlisted-connection entry points receiving explicit run/source/manifest/expiry projection from the validated test profile. Fixed loopback/test-role/name validation and connection/session safeguards apply. Selection is not operation authority; caller loader/runner verifies expected hashes and separate approval. Existing runtime/offline/default methods are preserved. Cross-owner negative/default/no-connection tests are added; actual adapter/root/test-host threading and disposable DB operation qualification remain pending. No database creation/migration/reset or existing app data operations are authorized by this code.


### Explicit disposable AUD/test bridges — 2026-11-08

ADR-0025 preparation adds explicit AUD shared/isolated/offline test enlistment and opt-in IAM/TEN/offline-policy adapters, plus a profile-bound catalog-floor writer. The same AuditTransactionContext staging/commit implementation, one-second budget and custody semantics are retained; default constructors and runtime paths still select their original validation. No ambient/global profile is registered. Offline/no-connection tests cover case-model isolation, expired binding, closed caller roots and missing custody. Owner transaction/test-host/transport integration and actual DB qualification remain pending. No DB/role/HBA operations are granted or executed.

ADR-0025 fixture wiring continuation: shared test-only composition captures the explicit profile and supplies actual owner factories/adapters. Initializer, HTTP and injected-fault paths are being retargeted without changing business assertions or default/runtime target rules. No database operations were performed; full native/isolated fixture wiring and selected-target integration evidence remain pending.

The disposable fault-injection fixtures now pass the selected profile into the actual AUD enlistment adapter before injecting an authentication fault. The full regression also found a test initialization order error in the ART owner fixture. Its selection now precedes construction of the owner factories.

T12.3c-1 (2026-11-17): `LocalAuthenticationService` accepts an optional `IAuthorityFence` (default `Inactive`, no behavior change). With the enforced fence its writers lock the authority fence before reading facts and advance the epoch only when authority changes; see FEAT-IAM-001 and the [12.3c scope](../../../engineering/t12-3c-writer-coverage-scope.vi.md). Trusted time is read only after the fence wait, so session expiry, lockout and session/audit stamps reflect the moment the writer holds the fence (PR #35 round-1 fix, PR35-IAM-FENCE-TIME-001).

T12.3d-1 (2026-11-27): `Program.cs` adds the offline `service inspect|apply|spki` command ([12.3d scope](../../../engineering/t12-3d-internal-permit-scope.vi.md)); no local account and session behavior change.

Review remediation (2026-12-25): `LocalAuthenticationService.InitializeBootAsync` now reads and adopts `AuthorityClockFloors` inside the transaction **after** `AcquireFenceAsync` (closing the cross-process pre-fence clock-floor TOCTOU race under 12.3c D1); `DisableOfflineAsync` advances the authority epoch only when principal status or at least one active session actually changed (12.3c D2). `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and aligned EF Core packages/lockfiles bumped from `10.0.11` to `10.0.16` to remediate `GHSA-fq9x-gv3c-8fxr` (`NU1903`) and `GHSA-47j5-f64q-w7xc` (`NU1902`).

T12.3e (2026-12-31): `Kordra.slnx` adds `Kordra.ControlWorker` and `ControlWorker.Tests`; no local account or browser session behavior change.
