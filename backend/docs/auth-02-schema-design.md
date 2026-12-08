# AUTH-02 · Staff Identity and MySQL design

**Review checkpoint.** Extend the existing `MobiBoxDbContext` with Identity, a refresh-token store, and two nullable Services actor references. Use one additive migration after `20261203085248_AddSubscriptionBilling`. AUTH-02 is the design and baseline inspection. The migration and its application belong to AUTH-03 after review.

## Existing model and deployment baseline

- The backend is `feature/backend` at `666e549`. The nested frontend repository is `feature/services-flow` at `7b57da6`. Both had local changes at the start of the review.
- The current context derives from `DbContext` and configures `operators`, `services`, `subscribers`, `subscriptions`, `charges`, and `otp_challenges`, with catalog `HasData` and the existing Services soft-delete filter. The API uses JWT bearer for the current subscription permissions. Staff Identity and refresh storage are absent. [Context](../src/MobiBoxLite.Infrastructure/Persistence/MobiBoxDbContext.cs) · [Snapshot](../src/MobiBoxLite.Infrastructure/Persistence/Migrations/MobiBoxDbContextModelSnapshot.cs) · [Current authorization](../src/MobiBoxLite.API/Configuration/StaffAuthorization.cs) · [AUTH-01 audit](auth-01-audit.md)
- MySQL 8.4.13 reports all six InnoDB tables and these applied migrations in `__EFMigrationsHistory`, in order.

| Applied migration | Scope |
| --- | --- |
| `20261126074731_InitialServices` | Operators and Services catalog |
| `20261201131505_AddEnrollmentPersistence` | Subscribers, subscriptions, charges, and OTP challenges |
| `20261203082810_AddCheckoutRequests` | Checkout request and challenge persistence |
| `20261203085248_AddSubscriptionBilling` | Billing and cancellation persistence |

The projects target .NET 10. Keep Pomelo 9.0.0 and EF Core 9.0.23. Add `Microsoft.AspNetCore.Identity.EntityFrameworkCore` **9.0.23** in Infrastructure at implementation. Its EF Relational dependency matches the current project pin, and Pomelo 9.0.0 supports EF Core 9.x. Restore, build, and inspect the generated provider SQL in AUTH-03. [Infrastructure project](../src/MobiBoxLite.Infrastructure/MobiBoxLite.Infrastructure.csproj) · [Microsoft package metadata](https://www.nuget.org/packages/Microsoft.AspNetCore.Identity.EntityFrameworkCore/9.0.23) · [Pomelo 9.0.0 release](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/releases/tag/9.0.0)

## Identity schema and ownership

Infrastructure owns `ApplicationUser : IdentityUser<Guid>` and changes the same context to `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. Call Identity's base model configuration first, then apply staff constraints and the existing business configurations. Register Identity core, roles, and EF stores on that context. API authentication remains JWT bearer. Application owns the auth contracts and `ICurrentUserService`, API resolves the authenticated actor, and Domain uses plain identifiers. The staff store has no relationship to customer subscribers or their Checkout sessions. [Microsoft Identity model customization](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/customize-identity-model?view=aspnetcore-9.0)

| Table | Proposed fields and constraints |
| --- | --- |
| `AspNetUsers` | `Id` GUID primary key assigned at creation and immutable. Required `Email`, `NormalizedEmail`, `UserName`, and `NormalizedUserName` up to 256 characters. Set the internal username to the staff GUID in `N` format and use `FindByEmailAsync` with the trimmed email for sign-in. Make `NormalizedEmail` required and unique in MySQL in addition to `RequireUniqueEmail`. Keep the unique normalized-username index. Use Identity's normalizer and `utf8mb4_0900_bin` for normalized keys so database equality follows the normalized values. |
| `AspNetUsers` staff state | Required `FullName` up to 160 characters, `IsEnabled` boolean, `MustChangePassword` boolean, and nullable `LastLoginAtUtc` (`datetime(6)`). Null means the user has never signed in. Update last login only on a successful password sign-in, including a restricted first sign-in. Keep Identity's `PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, `AccessFailedCount`, `LockoutEnd`, and `LockoutEnabled`. Administrative disable is independent of lockout. |
| `AspNetRoles` | GUID primary key, `Name`, unique normalized role name, and concurrency stamp. Seed exactly `Admin`, `Editor`, and `Viewer`. |
| `AspNetUserRoles` | Identity's `(UserId, RoleId)` primary key and foreign keys to users and roles. Add a unique index on `UserId` to enforce at most one membership per user. Provisioning and role replacement each commit exactly one valid role. Treat missing or unsupported membership as ineligible for staff authentication. |
| `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins`, `AspNetUserTokens` | Standard Identity tables and foreign keys. Keep the Identity key layouts, with bounded provider/key lengths for MySQL indexes. Staff permissions come from the single role. Refresh credentials use the separate table below. |

Use the same GUID mapping for every staff identifier and FK, proposed as `char(36)` with ASCII and `ascii_bin` collation. IDs remain opaque strings in JSON and the JWT `sub`. Store auth timestamps in UTC and verify the provider mapping for Identity's `LockoutEnd` in the generated migration. Admin-created users start enabled with `MustChangePassword=true`. Configure Identity to require 8 characters, uppercase, lowercase, and a number, with `RequireNonAlphanumeric=false` and `RequiredUniqueChars=1`. Enable lockout for new accounts and apply a 15-minute lockout after five failed password attempts. Use a token clock independent of `Billing:DevelopmentUtcNow`. [Billing clock registration](../src/MobiBoxLite.API/Configuration/BillingRegistration.cs)

## Refresh persistence and rotation

| `staff_refresh_tokens` field | Proposed meaning |
| --- | --- |
| `id` | `bigint` primary key. |
| `user_id` | Required GUID FK to `AspNetUsers.Id` with delete restricted. Staff accounts are disabled in place. |
| `session_id`, `generation` | Random GUID per login, also carried as `sid` in its access JWTs. Generation starts at zero and increments on rotation. `UNIQUE (user_id, session_id, generation)` allows one successor at each step and supports session and user lookups. |
| `token_digest` | Unique `binary(32)`. Generate 32 cryptographically random bytes, send their base64url representation only in the cookie, and store the SHA-256 digest of the decoded bytes. |
| `issued_at_utc`, `expires_at_utc` | Required UTC `datetime(6)` with expiry after issuance. Propose a rolling seven days from each issuance. MySQL is authoritative and the cookie expiry matches. Access tokens last 15 minutes. |
| `consumed_at_utc`, `revoked_at_utc` | Nullable UTC `datetime(6)`. Successful rotation consumes the prior credential. Logout and account changes revoke outstanding credentials. A token is usable only while both timestamps are null and expiry is in the future. Keep consumed rows available to reject replay. |

Use the existing MySQL `READ COMMITTED` transaction and locking pattern. Login issuance, refresh, logout, password change, role change, and status change all acquire the affected user row lock first on the same scoped context and connection. Refresh resolves the digest to a user, acquires the user lock, and re-reads the token and current account state. Check the current role, enabled status, password restriction, and expiry using one UTC timestamp after locking. A conditional update must consume exactly one usable row before inserting the next generation in the same transaction. Return the new access token and cookie only after commit. Rollback leaves the predecessor unconsumed. On replay or a concurrent loss, return `401` without issuing or clearing a cookie. [Existing transaction and row-lock pattern](../src/MobiBoxLite.Infrastructure/Repositories/BillingRepository.cs)

For logout, use the signed JWT's `sub` and `sid` to revoke the family's outstanding credentials, including a successor that won a concurrent rotation. A late response from that rotation can only set a credential that the database has already revoked. Other sessions remain usable. The AUTH-01 cookie proposal is host-only `MobiBox.StaffRefresh` with `Secure`, `HttpOnly`, `SameSite=Strict`, and path `/api/auth`. Staff and Checkout use their own cookies and session boundaries. [AUTH-01 lifetime and transport](auth-01-audit.md#account-and-session-lifecycle)

## Services actor fields

Add nullable `services.created_by_user_id` and `services.updated_by_user_id`, each indexed and each referencing `AspNetUsers.Id` with delete restricted. Map `CreatedBy` and `UpdatedBy` as `Guid?` on the Service entity. Keep foreign key configuration in Infrastructure. Existing and catalog seed rows start with null in both fields. A later staff write can fill `UpdatedBy` while the historical creator stays unknown. Service request and response DTOs, create `Location`, legacy `subscriptions.cancelled_by` values, and existing subscriber aggregates retain their current contracts and data. [Service manager](../src/MobiBoxLite.Application/Services/ServiceManager.cs) · [Service responses](../src/MobiBoxLite.Application/Contracts/ServiceResponses.cs) · [Count update](../src/MobiBoxLite.Infrastructure/Persistence/MobiBoxDbContext.cs)

| Operation | Actor behavior |
| --- | --- |
| Staff creates a service | Set both fields from the request's authenticated `ICurrentUserService` in the create save. |
| Staff edits, changes status, or soft-deletes a service | Stamp `UpdatedBy` with a persisted change. Preserve `CreatedBy`. The soft-deleted row and its references remain available to enrollment history. |
| Repeated status, invalid input, conflict, or denied write | Preserve both fields when no business change persists. |
| Catalog seed, Checkout activation, billing and cancellation subscriber-count bookkeeping | Seed actors are null. Automated count updates preserve existing staff actors. |

## Bootstrap and account consistency

- **Startup.** After applying the migration explicitly, use a normal API startup scope to seed the fixed roles through `RoleManager` and provision the first Admin through `UserManager`. Read `Auth:BootstrapAdmin:Email`, `FullName`, and `Password` from configuration. Use user secrets for the development password and signing key. Serialize bootstrap per database using a named MySQL lock held on the same connection, and use one transaction for role inserts, user creation, and membership. Release the lock after commit or rollback. Bootstrap owns the first Admin only and initializes that account enabled with `MustChangePassword=false`. The existing business seed, SMS reader, and billing CLI modes retain their separate paths. [Existing named lock pattern](../src/MobiBoxLite.Infrastructure/Repositories/CheckoutRepository.cs) · [Startup](../src/MobiBoxLite.API/Program.cs)
- **Restart and conflicts.** Find roles by normalized name and add only missing rows. An existing matching Admin keeps their password, stamps, profile, role, enabled state, and restriction flag. Read and validate the password for new provisioning only. If staff already exist, skip automatic account creation. Surface a configured email collision with a non-Admin or a changed bootstrap address without modifying those accounts. With no settings, role seeding can finish and report that first Admin provisioning is pending. Incomplete credentials for an attempted bootstrap fail with a redacted diagnostic and roll back that attempt.
- **Login and password change.** Keep password failure counter and lockout writes consistent under the user lock, including attempts that return the generic `401`. On a valid password change, commit the Identity hash/stamps, restriction clear, and revocation of all user refresh sessions together. Clear the cookie after commit and require a new sign-in. A previously restricted JWT keeps its restricted permissions through expiry.
- **Disable and role change.** Disable and revoke all outstanding refresh sessions in one commit. Re-enabling leaves prior revocations intact. Replace a role under the same user lock and transaction. Remove and save the old membership before inserting the new one so the unique `UserId` index stays valid. A failed replacement restores the old role. Enforce the API's self-disable and self-demotion restrictions before mutation. Existing access JWTs retain their role and restriction snapshot through expiry. The next successful refresh uses the current role and restriction.

## Additive migration plan

1. Create the two Identity principal tables, then the five Identity dependent tables and their indexes. Add the normalized email and one-membership constraints.
2. Create `staff_refresh_tokens` with its user FK, unique digest and unique session generation.
3. Add the two nullable actor columns, indexes, and FKs to `services`. Use no default actor or historical backfill. Review the snapshot and migration SQL for business data updates, catalog seed changes, or alterations to existing keys and filters.
4. Apply with the existing EF migrator and retain the four previous migration records. Seed staff roles and first Admin at runtime after schema deployment. Use a single migration runner. MySQL DDL can commit implicitly, so rehearse on an isolated copy and inspect schema and history if deployment stops partway. Down would remove the two actor FKs and columns, refresh table, then Identity dependents and principals. That would discard staff and attribution history, so preserve a backup before any rollback. [MySQL implicit commits](https://dev.mysql.com/doc/refman/8.4/en/implicit-commit.html)

## Verification at implementation

| Isolated check | Expected result |
| --- | --- |
| Fresh disposable schema, migrate from zero to head | Six business tables, seven Identity tables, `staff_refresh_tokens`, and EF history. Verify all nine existing business FKs, catalog seed IDs and totals, new actor and refresh FKs, unique normalized email and role membership, and the clean model check. |
| Upgrade disposable schema at `AddSubscriptionBilling` with development fixtures and synthetic Checkout and billing data | Build the baseline at the current head, record stable IDs and business values, then apply the additive migration. Compare every pre-existing business column by key. Include edited and archived catalog rows, operators, subscriber counts, enrollments, charge and refund history, and OTP challenges. All pre-existing fields and relationships compare equal. Both actor columns start null. The four previous history entries remain and one is added. |
| First startup, second startup, and concurrent startup | Exactly three roles and one configured bootstrap Admin with one membership. Restart after changing the Admin password and the configured bootstrap value. Check credential preservation without printing hashes or secrets. A duplicate normalized email and a second effective role are rejected. |
| Later auth/session checks | Verify Identity lockout and its stored deadline. With an auth token test clock, verify one successful rotation per token, replay and expiry rejection, and races with disable, logout, and password change. Role changes take effect on refresh. Test rollback of a failed rotation or role replacement. |
| Later Services and Checkout checks | Run the Services regression suite. Verify actor changes on staff writes, actor preservation on automated count changes, and public Checkout without a staff session. |

All proposed migration, bootstrap, session, and post-change regression checks are **unrun in AUTH-02**. The read-only baseline confirmed six business tables, nine business foreign keys, four applied migrations, and zero Services actor columns. From `backend`, the existing release build reported `No changes have been made to the model since the last migration.` with the following command.

```powershell
dotnet ef migrations has-pending-model-changes --project .\src\MobiBoxLite.Infrastructure --startup-project .\src\MobiBoxLite.API --configuration Release --no-build
```

Select the development schema in MySQL Workbench and run the following read-only check. Today it lists the four migrations and zero actor columns. After implementation on a disposable schema, it should list the additional migration and both nullable columns.

```sql
SELECT MigrationId, ProductVersion
FROM __EFMigrationsHistory
ORDER BY MigrationId;

SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = 'services'
  AND COLUMN_NAME IN ('created_by_user_id', 'updated_by_user_id');
```

## Decisions for review

- Confirm GUID staff IDs and nullable, FK-backed actor fields. Confirm that a repeated status with no persisted business change keeps the previous actor.
- Confirm a rolling seven-day refresh window per issuance, with no absolute family cap specified, and the AUTH-01 cookie proposal. Browser transport verification is a later checkpoint.
- Confirm that the bootstrap Admin can sign in directly and that startup provisions an account only when the staff store is empty. Admin-created staff always receive the first-password restriction.
