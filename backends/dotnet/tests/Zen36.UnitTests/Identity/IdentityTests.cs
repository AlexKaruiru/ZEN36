using System.Text.Json;
using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Crm;
using Zen36.Modules.Edms;
using Zen36.Modules.FixedAssets;
using Zen36.Modules.Hr;
using Zen36.Modules.Identity;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;
using Zen36.Modules.Inventory;
using Zen36.Modules.Ledger;
using Zen36.Modules.Legal;
using Zen36.Modules.Pos;
using Zen36.Modules.Procurement;
using Zen36.Modules.Sales;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Identity;

/// <summary>Sign-in, lockout, refresh rotation, maker-checker on users/roles, licence-cut permissions. Real SQL and JWT checks need the host (see TEST_LOG).</summary>
public sealed class IdentityTests
{
    private const string Setup = "setup-secret";
    private const string AdminPassword = "Adm1n-password";

    private readonly Store store = new();
    private readonly User user = new();
    private readonly Clock clock = new();
    private readonly Policy policy = new();
    private readonly Options options = new();
    private readonly ModuleRegistry registry = new([new IdentityModule(), new PosModule()]); // licence: core + pos only

    private static CancellationToken Ct => CancellationToken.None;

    private AuthService Auth => new(
        store, store, new Hasher(), new Issuer(), new PermissionResolver(store, registry, options, []), registry, user, clock, options, Microsoft.Extensions.Options.Options.Create(new AuthOptions()));

    private UserAdminService Admin => new(store, store, Auth, new PermissionResolver(store, registry, options, []), registry, user, clock, policy);

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private async Task BootstrapAsync() =>
        Ok(await Auth.BootstrapAsync(new(Setup, "Admin", "admin@zen36.local", "First Admin", AdminPassword), "10.0.0.1", Ct));

    [Fact]
    public async Task Bootstrap_once_then_admin_signs_in_with_every_licensed_permission()
    {
        Assert.Equal("iam.bootstrap_closed", (await Auth.BootstrapAsync(new("wrong", "admin", "a@b.co", "A", AdminPassword), null, Ct)).Error.Code);
        await BootstrapAsync();
        Assert.Equal("iam.bootstrap_closed", (await Auth.BootstrapAsync(new(Setup, "admin2", "b@b.co", "B", AdminPassword), null, Ct)).Error.Code);
        Assert.Equal("system:bootstrap", store.Users[0].VerifiedBy);

        var tokens = Ok(await Auth.LoginAsync(new("ADMIN", AdminPassword), "10.0.0.2", Ct));
        Assert.False(tokens.MustChangePassword);
        Assert.Equal(registry.Permissions.Order(StringComparer.Ordinal), Issuer.Permissions(tokens.AccessToken)); // "*" = all switched-on modules
        Assert.Contains("pos.sales.create", Issuer.Permissions(tokens.AccessToken));
        Assert.DoesNotContain(Issuer.Permissions(tokens.AccessToken), p => p.StartsWith("fin.", StringComparison.Ordinal)); // ledger not licensed here
        Assert.Equal([SecurityEventKind.Bootstrap, SecurityEventKind.LoginSucceeded], store.Events.Select(e => e.Kind));
    }

    [Fact]
    public async Task Wrong_passwords_lock_the_account_and_only_an_admin_unlocks_it()
    {
        await BootstrapAsync();
        Assert.Equal("iam.invalid_credentials", (await Auth.LoginAsync(new("nobody", "x"), null, Ct)).Error.Code);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("iam.invalid_credentials", (await Auth.LoginAsync(new("admin", "wrong-pass-1"), null, Ct)).Error.Code);
        }

        Assert.Equal("iam.account_locked", (await Auth.LoginAsync(new("admin", AdminPassword), null, Ct)).Error.Code);
        Assert.Contains(store.Events, e => e.Kind == SecurityEventKind.LockedOut);

        user.Name = "admin";
        Assert.Equal("iam.cannot_approve_self", (await Admin.UnlockUserAsync(store.Users[0].Id, null, Ct)).Error.Code); // nobody unlocks themselves
        user.Name = "security.officer";
        Assert.False(Ok(await Admin.UnlockUserAsync(store.Users[0].Id, null, Ct)).IsLocked);
        Ok(await Auth.LoginAsync(new("admin", AdminPassword), null, Ct));
    }

    [Fact]
    public async Task Refresh_rotates_and_a_reused_token_ends_the_whole_session()
    {
        await BootstrapAsync();
        var first = Ok(await Auth.LoginAsync(new("admin", AdminPassword), null, Ct));
        var second = Ok(await Auth.RefreshAsync(new(first.RefreshToken), null, Ct));
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        Assert.Equal("iam.refresh_invalid", (await Auth.RefreshAsync(new(first.RefreshToken), null, Ct)).Error.Code); // stolen copy replayed
        Assert.Equal("iam.refresh_invalid", (await Auth.RefreshAsync(new(second.RefreshToken), null, Ct)).Error.Code); // family ended
        Assert.Contains(store.Events, e => e.Kind == SecurityEventKind.RefreshReuseDetected);

        var third = Ok(await Auth.LoginAsync(new("admin", AdminPassword), null, Ct));
        Assert.True((await Auth.LogoutAsync(new(third.RefreshToken), null, Ct)).Value);
        Assert.Equal("iam.refresh_invalid", (await Auth.RefreshAsync(new(third.RefreshToken), null, Ct)).Error.Code);
    }

    [Fact]
    public async Task New_role_and_user_wait_for_a_second_admin_and_the_first_sign_in_forces_a_new_password()
    {
        await BootstrapAsync();
        policy.Required = true;
        user.Name = "admin";
        Assert.Equal("iam.permissions_unknown", (await Admin.CreateRoleAsync(new("TELLER", "Teller", ["pos.sales.create", "fin.journals.post"]), Ct)).Error.Code);
        var role = Ok(await Admin.CreateRoleAsync(new("teller", "Teller", ["pos.sales.create", "pos.shifts.open"]), Ct));
        Assert.Equal((ApprovalStatus.Pending, 0), (role.Status, role.Permissions.Count));
        Assert.Equal("iam.role_not_found", (await Admin.CreateUserAsync(new("jane.k", "jane@zen36.local", "Jane K", ["TELLER"], "Temp-pass-123"), Ct)).Error.Code);

        user.Name = "checker";
        Assert.Equal(["pos.sales.create", "pos.shifts.open"], Ok(await Admin.ApproveRoleAsync(role.Id, new("ok"), Ct)).Permissions);

        user.Name = "admin";
        Assert.Equal("iam.password_weak", (await Admin.CreateUserAsync(new("jane.k", "jane@zen36.local", "Jane K", ["TELLER"], "short1"), Ct)).Error.Code);
        var jane = Ok(await Admin.CreateUserAsync(new("Jane.K", "Jane@Zen36.local", "Jane K", ["teller"], "Temp-pass-123"), Ct));
        Assert.Equal(("jane.k", ApprovalStatus.Pending), (jane.UserName, jane.Status));
        Assert.Equal("iam.user_exists", (await Admin.CreateUserAsync(new("jane2", "jane@zen36.local", "Jane", ["TELLER"], "Temp-pass-123"), Ct)).Error.Code);
        Assert.Equal("iam.account_inactive", (await Auth.LoginAsync(new("jane.k", "Temp-pass-123"), null, Ct)).Error.Code);

        user.Name = "checker";
        Assert.Equal(["TELLER"], Ok(await Admin.ApproveUserAsync(jane.Id, null, Ct)).Roles);

        var first = Ok(await Auth.LoginAsync(new("jane@zen36.local", "Temp-pass-123"), null, Ct));
        Assert.True(first.MustChangePassword);
        Assert.Empty(Issuer.Permissions(first.AccessToken)); // nothing allowed until the password is changed

        user.Name = "jane.k";
        Assert.Equal("iam.password_reused", (await Auth.ChangePasswordAsync(new("Temp-pass-123", "Temp-pass-123"), null, Ct)).Error.Code);
        Assert.Equal("iam.password_weak", (await Auth.ChangePasswordAsync(new("Temp-pass-123", "jane.k-2027-x"), null, Ct)).Error.Code);
        Ok(await Auth.ChangePasswordAsync(new("Temp-pass-123", "Teller-2027-pw"), null, Ct));
        Assert.Equal("iam.refresh_invalid", (await Auth.RefreshAsync(new(first.RefreshToken), null, Ct)).Error.Code); // sessions ended

        var signedIn = Ok(await Auth.LoginAsync(new("jane.k", "Teller-2027-pw"), null, Ct));
        Assert.Equal(["pos.sales.create", "pos.shifts.open"], Issuer.Permissions(signedIn.AccessToken));

        // A role change waits for approval; the old permissions stay in force meanwhile.
        user.Name = "admin";
        Ok(await Admin.SetRolePermissionsAsync(role.Id, new(["pos.sales.create", "pos.sales.void"]), Ct));
        Assert.Equal(["pos.sales.create", "pos.shifts.open"], Issuer.Permissions(Ok(await Auth.LoginAsync(new("jane.k", "Teller-2027-pw"), null, Ct)).AccessToken));
        user.Name = "checker";
        Ok(await Admin.ApproveRoleAsync(role.Id, null, Ct));
        Assert.Equal(["pos.sales.create", "pos.sales.void"], Issuer.Permissions(Ok(await Auth.LoginAsync(new("jane.k", "Teller-2027-pw"), null, Ct)).AccessToken));
    }

    [Fact]
    public async Task Supervision_password_rules_never_expiring_passwords_and_session_limits()
    {
        await BootstrapAsync();
        user.Name = "admin";

        // Supervision per role per module: only for switched-on modules; it travels in the token.
        Assert.Equal("iam.permissions_unknown", (await Admin.CreateRoleAsync(new("JR", "Junior", ["pos.sales.create", "supervised:fin"]), Ct)).Error.Code);
        Ok(await Admin.CreateRoleAsync(new("JR", "Junior", ["pos.sales.create", "supervised:pos"]), Ct));
        var jr = Ok(await Admin.CreateUserAsync(new("jr.k", "jr@zen36.local", "Junior", ["JR"], "Temp-pass-123"), Ct));

        // A supervised maker's record waits for a checker even where config says no approval.
        var record = Role.Create("X1", "X", ["pos.sales.void"]).Value;
        user.Supervised = "core";
        record.ApplyApprovalPolicy(policy, "core.role", user, clock.UtcNow);
        Assert.Equal(ApprovalStatus.Pending, record.Status);
        user.Supervised = null;
        record.ApplyApprovalPolicy(policy, "core.role", user, clock.UtcNow);
        Assert.Equal(ApprovalStatus.Approved, record.Status);

        // Password strength comes from config.
        options.CurrentValue.PasswordRequireSymbol = true;
        user.Name = "jr.k";
        var weak = (await Auth.ChangePasswordAsync(new("Temp-pass-123", "Junior2027pw"), null, Ct)).Error;
        Assert.Equal("iam.password_weak", weak.Code);
        Assert.Contains("a symbol", weak.Message);
        Ok(await Auth.ChangePasswordAsync(new("Temp-pass-123", "Junior-2027-pw"), null, Ct));
        Assert.Equal(["pos.sales.create", "supervised:pos"], Issuer.Permissions(Ok(await Auth.LoginAsync(new("jr.k", "Junior-2027-pw"), null, Ct)).AccessToken));

        // Never-expiring password: set by another admin only; others still expire after Iam:PasswordExpiryDays.
        user.Name = "admin";
        Assert.True((await Admin.SetPasswordNeverExpiresAsync(store.Users[0].Id, true, null, Ct)).IsFailure); // not on yourself
        Assert.True(Ok(await Admin.SetPasswordNeverExpiresAsync(jr.Id, true, null, Ct)).PasswordNeverExpires);
        clock.UtcNow = clock.UtcNow.AddDays(100);
        Assert.False(Ok(await Auth.LoginAsync(new("jr.k", "Junior-2027-pw"), null, Ct)).MustChangePassword);
        Assert.True(Ok(await Auth.LoginAsync(new("admin", AdminPassword), null, Ct)).MustChangePassword);

        // Inactivity ends a session; so does the session limit however active it is.
        var idle = Ok(await Auth.LoginAsync(new("jr.k", "Junior-2027-pw"), null, Ct));
        clock.UtcNow = clock.UtcNow.AddMinutes(31);
        Assert.Equal("iam.session_expired", (await Auth.RefreshAsync(new(idle.RefreshToken), null, Ct)).Error.Code);

        var busy = Ok(await Auth.LoginAsync(new("jr.k", "Junior-2027-pw"), null, Ct));
        var refreshes = 0;
        while (true)
        {
            clock.UtcNow = clock.UtcNow.AddMinutes(20);
            var next = await Auth.RefreshAsync(new(busy.RefreshToken), null, Ct);
            if (next.IsFailure)
            {
                Assert.Equal("iam.session_expired", next.Error.Code);
                break;
            }

            busy = next.Value;
            refreshes++;
        }

        Assert.Equal(36, refreshes); // 12 hours of 20-minute refreshes
    }

    [Fact]
    public async Task Organisation_tree_and_branch_scope_in_the_token()
    {
        await BootstrapAsync();
        user.Name = "admin";
        var org = new OrganisationService(store, store, user, clock, options);
        Ok(await org.CreateAsync(new("hq", "Head office", OrgUnitKind.Company, null), Ct));
        Assert.Equal("iam.branches_off", (await org.CreateAsync(new("NBO", "Nairobi", OrgUnitKind.Branch, "HQ"), Ct)).Error.Code); // single-site client
        Ok(await org.CreateAsync(new("HQ-ICT", "ICT", OrgUnitKind.Department, "HQ"), Ct)); // departments work either way
        options.CurrentValue.Branches = true;
        Assert.Equal("iam.one_company", (await org.CreateAsync(new("CO2", "Second", OrgUnitKind.Company, null), Ct)).Error.Code);
        var nbo = Ok(await org.CreateAsync(new("NBO", "Nairobi", OrgUnitKind.Branch, "HQ"), Ct));
        Assert.Equal("iam.org_unit_invalid", (await org.CreateAsync(new("WST", "Westlands", OrgUnitKind.Branch, "NBO"), Ct)).Error.Code);
        Ok(await org.CreateAsync(new("NBO-FIN", "Finance", OrgUnitKind.Department, "NBO"), Ct));
        Ok(await org.CreateAsync(new("MSA", "Mombasa", OrgUnitKind.Branch, "HQ"), Ct));
        Assert.Equal("iam.org_unit_exists", (await org.CreateAsync(new("msa", "Again", OrgUnitKind.Branch, "HQ"), Ct)).Error.Code);
        Assert.Equal(["HQ", "HQ-ICT", "MSA", "NBO", "NBO-FIN"], await ((Zen36.Modules.Identity.Contracts.IOrganisation)org).WithDescendantsAsync("hq", Ct));
        Assert.Equal("iam.org_unit_has_children", (await org.SetActiveAsync(nbo.Id, false, Ct)).Error.Code);

        Ok(await Admin.CreateRoleAsync(new("TELLER", "Teller", ["pos.sales.create"]), Ct));
        var jane = Ok(await Admin.CreateUserAsync(new("jane.k", "jane@zen36.local", "Jane K", ["TELLER"], "Temp-pass-123"), Ct));
        Assert.True((await org.SetUserScopeAsync(store.Users[0].Id, new(["MSA"]), null, Ct)).IsFailure); // never on yourself
        Assert.Equal("iam.org_units_unknown", (await org.SetUserScopeAsync(jane.Id, new(["KSM"]), null, Ct)).Error.Code);
        var scope = Ok(await org.SetUserScopeAsync(jane.Id, new(["nbo"]), null, Ct));
        Assert.Equal(["NBO"], scope.Assigned);
        Assert.Equal(["NBO", "NBO-FIN"], scope.Effective!);

        user.Name = "jane.k";
        Ok(await Auth.ChangePasswordAsync(new("Temp-pass-123", "Teller-2027-pw"), null, Ct));
        Assert.Equal("NBO,NBO-FIN", Issuer.Units(Ok(await Auth.LoginAsync(new("jane.k", "Teller-2027-pw"), null, Ct)).AccessToken));
        Assert.Equal("*", Issuer.Units(Ok(await Auth.LoginAsync(new("admin", AdminPassword), null, Ct)).AccessToken)); // no scope = every unit

        options.CurrentValue.Branches = false; // switched off later: saved scope is ignored, not deleted
        Assert.Equal("*", Issuer.Units(Ok(await Auth.LoginAsync(new("jane.k", "Teller-2027-pw"), null, Ct)).AccessToken));
        user.Name = "admin";
        Assert.Equal("iam.branches_off", (await org.SetUserScopeAsync(jane.Id, new([]), null, Ct)).Error.Code);
        options.CurrentValue.Branches = true;
        Assert.Null(Ok(await org.SetUserScopeAsync(jane.Id, new([]), null, Ct)).Effective);
        Assert.Equal(2, store.Events.Count(e => e.Kind == SecurityEventKind.ScopeChanged));
    }

    [Fact]
    public async Task Company_details_for_the_documents()
    {
        const string png = "data:image/png;base64,iVBORw0KGgo=";
        var org = new OrganisationService(store, store, user, clock, options);
        SetCompanyRequest request = new(" 12 Moi Avenue\nNairobi ", "0700 000000", "info@zen.test", "", "p051234567a", png);
        Assert.Null((await org.GetCompanyAsync(Ct)).Name);
        Assert.Equal("iam.no_company", (await org.SetCompanyAsync(request, Ct)).Error.Code);
        Ok(await org.CreateAsync(new("HQ", "Zen Ltd", OrgUnitKind.Company, null), Ct));

        Assert.Equal(new CompanyDto("Zen Ltd", "12 Moi Avenue\nNairobi", "0700 000000", "info@zen.test", null, "P051234567A", png), Ok(await org.SetCompanyAsync(request, Ct)));
        SetCompanyRequest[] refused =
        [
            request with { Address = new string('x', 301) }, request with { Email = "info" }, request with { TaxPin = "P05 1" },
            request with { Logo = "https://zen.test/logo.png" }, request with { Logo = "data:image/png;base64,PHN2Zz4=" }, // <svg>
            request with { Logo = png + new string('A', CompanyDetails.MaxLogo) },
        ];
        foreach (var bad in refused)
        {
            Assert.Equal("iam.company_invalid", (await org.SetCompanyAsync(bad, Ct)).Error.Code);
        }

        Assert.Equal(png, (await org.GetCompanyAsync(Ct)).Logo); // a refused change changes nothing
        Assert.Null(Ok(await org.SetCompanyAsync(request with { Logo = null }, Ct)).Logo);

        foreach (var colour in new[] { "#12345", "#12345g", "red;", "a colour" })
        {
            Assert.Equal("iam.company_invalid", (await org.SetCompanyAsync(request with { Colour = colour }, Ct)).Error.Code);
        }

        Ok(await org.SetCompanyAsync(request with { Colour = " #7B4B2A " }, Ct));
        Assert.Equal(new BrandDto("Zen Ltd", png, "#7b4b2a"), await org.GetBrandAsync(Ct));
    }

    [Fact]
    public void Every_module_declares_the_permissions_of_its_manifest()
    {
        IModule[] modules =
        [
            new IdentityModule(), new LedgerModule(), new FixedAssetsModule(), new InventoryModule(), new ProcurementModule(), new SalesModule(), new HrModule(),
            new EdmsModule(), new LegalModule(), new CrmModule(), new PosModule(), new Zen36.Modules.Reporting.ReportingModule(), new Zen36.Modules.Education.EducationModule(), new Zen36.Modules.Tax.TaxModule(), new Zen36.Modules.Healthcare.HealthcareModule(),
            new Zen36.Modules.Clients.ClientsModule(), new Zen36.Modules.Desk.DeskModule(), new Zen36.Modules.Projects.ProjectsModule(), new Zen36.Modules.Banking.BankingModule(),
        ];
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "modules", "core.json")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        foreach (var module in modules)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "modules", module.Code + ".json")));
            var manifest = json.RootElement.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToList();
            Assert.True(manifest.SequenceEqual(module.Permissions), $"{module.Code}: code and modules/{module.Code}.json differ");
            Assert.All(module.Permissions, p => Assert.StartsWith(module.Code + ".", p));
        }
    }

    private sealed class Store : IIdentityRepository, IIdentityUnitOfWork
    {
        public List<AppUser> Users { get; } = [];

        public List<Role> Roles { get; } = [];

        public List<UserCredential> Credentials { get; } = [];

        public List<PasswordHistoryEntry> History { get; } = [];

        public List<RefreshToken> Tokens { get; } = [];

        public List<SecurityEvent> Events { get; } = [];

        public List<OrgUnit> Units { get; } = [];

        public List<UserOrgScope> Scopes { get; } = [];

        public Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OrgUnit>>([.. Units]);

        public Task<OrgUnit?> GetOrgUnitAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Units.FirstOrDefault(u => u.Id == id));

        public void Add(OrgUnit unit) => Units.Add(unit);

        public CompanyDetails? Company { get; private set; }

        public Task<CompanyDetails?> GetCompanyDetailsAsync(CancellationToken cancellationToken) => Task.FromResult(Company);

        public void Add(CompanyDetails details) => Company = details;

        public Task<IReadOnlyList<UserOrgScope>> GetScopeRowsAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<UserOrgScope>>([.. Scopes.Where(r => r.UserId == userId)]);

        public void Add(UserOrgScope row) => Scopes.Add(row);

        public void Remove(UserOrgScope row) => Scopes.Remove(row);

        public Task<bool> AnyUsersAsync(CancellationToken cancellationToken) => Task.FromResult(Users.Count > 0);

        public Task<IReadOnlyList<AppUser>> ListUsersAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AppUser>>(Users);

        public Task<AppUser?> GetUserAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Users.SingleOrDefault(u => u.Id == id));

        public Task<AppUser?> FindUserAsync(string userNameOrEmail, CancellationToken cancellationToken) =>
            Task.FromResult(Users.SingleOrDefault(u => u.UserName == userNameOrEmail || u.Email == userNameOrEmail));

        public void Add(AppUser user) => Users.Add(user);

        public Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Role>>(Roles);

        public Task<Role?> GetRoleAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Roles.SingleOrDefault(r => r.Id == id));

        public Task<IReadOnlyList<Role>> FindRolesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Role>>(Roles.Where(r => codes.Contains(r.Code)).ToList());

        public Task<IReadOnlyList<Role>> GetRolesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Role>>(Roles.Where(r => ids.Contains(r.Id)).ToList());

        public void Add(Role role) => Roles.Add(role);

        public Task<UserCredential?> GetCredentialAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(Credentials.SingleOrDefault(c => c.Id == userId));

        public Task<IReadOnlyList<UserCredential>> GetCredentialsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<UserCredential>>(Credentials.Where(c => userIds.Contains(c.Id)).ToList());

        public void Add(UserCredential credential) => Credentials.Add(credential);

        public Task<IReadOnlyList<string>> RecentPasswordHashesAsync(Guid userId, int count, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(History.Where(h => h.UserId == userId).OrderByDescending(h => h.ChangedAt).Take(count).Select(h => h.PasswordHash).ToList());

        public void Add(PasswordHistoryEntry entry) => History.Add(entry);

        public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken) => Task.FromResult(Tokens.SingleOrDefault(t => t.TokenHash == tokenHash));

        public Task<IReadOnlyList<RefreshToken>> ActiveRefreshTokensAsync(Guid userId, Guid? familyId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RefreshToken>>(Tokens.Where(t => t.UserId == userId && t.RevokedAt == null && (familyId == null || t.FamilyId == familyId)).ToList());

        public Task<DateTimeOffset?> FamilyStartedAtAsync(Guid familyId, CancellationToken cancellationToken) =>
            Task.FromResult(Tokens.Where(t => t.FamilyId == familyId).Select(t => (DateTimeOffset?)t.CreatedAt).Min());

        public void Add(RefreshToken token) => Tokens.Add(token);

        public void Add(SecurityEvent securityEvent) => Events.Add(securityEvent);

        public Task<IReadOnlyList<SecurityEvent>> ListSecurityEventsAsync(Guid? userId, DateTimeOffset? from, DateTimeOffset? to, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SecurityEvent>>(Events.Where(e => userId == null || e.UserId == userId).Take(take).ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var sizes = (Users.Count, Roles.Count, Credentials.Count, History.Count);
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                Users.RemoveRange(sizes.Item1, Users.Count - sizes.Item1);
                Roles.RemoveRange(sizes.Item2, Roles.Count - sizes.Item2);
                Credentials.RemoveRange(sizes.Item3, Credentials.Count - sizes.Item3);
                History.RemoveRange(sizes.Item4, History.Count - sizes.Item4);
            }

            return result;
        }

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    /// <summary>Not a real hash: the PBKDF2 hasher is covered by the host; here only "same password or not" matters.</summary>
    private sealed class Hasher : IPasswordHasher
    {
        public string Hash(string password) => "plain:" + password;

        public (bool Ok, bool NeedsRehash) Verify(string hash, string password) => (hash == "plain:" + password, false);
    }

    /// <summary>Readable stand-in for the JWT: "user|perm,perm".</summary>
    private sealed class Issuer : IAccessTokenIssuer
    {
        public static IReadOnlyList<string> Permissions(string token) => token.Split('|')[1].Split(',', StringSplitOptions.RemoveEmptyEntries);

        public static string Units(string token) => token.Split('|')[2];

        public (string Token, DateTimeOffset ExpiresAt) Issue(AppUser user, IReadOnlyCollection<string> permissions, IReadOnlyCollection<string>? orgUnits, bool mustChangePassword, DateTimeOffset now) =>
            ($"{user.UserName}|{string.Join(',', permissions)}|{(orgUnits is null ? "*" : string.Join(',', orgUnits))}", now.AddMinutes(15));
    }

    private sealed class User : ICurrentUser
    {
        public string? Name { get; set; }

        public string? UserName => Name;

        public bool HasPermission(string permission) => true;

        public string? Supervised { get; set; }

        public bool IsSupervisedIn(string module) => module == Supervised;
    }

    private sealed class Policy : IApprovalPolicy
    {
        public bool Required { get; set; }

        public bool IsRequired(string recordType) => Required;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2027, 4, 10, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<IamOptions>
    {
        public IamOptions CurrentValue { get; } = new() { BootstrapToken = Setup };

        public IamOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<IamOptions, string?> listener) => null;
    }
}
