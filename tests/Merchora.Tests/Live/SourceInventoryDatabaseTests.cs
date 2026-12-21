using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;
using static Merchora.Tests.S4Inventory;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private async Task<Role[]> CatalogInventory()
    {
        await using var connection = new NpgsqlConnection(owner);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT rolname, rolcanlogin, has_schema_privilege(oid,@schema,'USAGE')
            FROM pg_roles WHERE right(rolname,33)=@suffix
            """, connection);
        command.Parameters.AddWithValue("schema", schema);
        command.Parameters.AddWithValue("suffix", "_" + id);
        await using var reader = await command.ExecuteReaderAsync();
        var catalog = new List<Role>();
        while (await reader.ReadAsync())
        {
            var login = reader.GetBoolean(1);
            if (login != reader.GetBoolean(2)) return [];
            catalog.Add(new(reader.GetString(0)[..^33], login));
        }
        return catalog.ToArray();
    }

    private async Task StageInventory()
    {
        await SourceSetup();
        await CreatePrivateAndLegacyProfiles();
        await StageDeclaredRoles();
    }

    private async Task StageDeclaredRoles()
    {
        Assert.True(S4Coverage.Exact(Roles.Select(x => x with { Retained = true }), await CatalogInventory()));
        var retirement = Roles.Where(x => !x.Retained).Select(x => x.Name + "_" + id).ToArray();
        await Cutover().StageAsync(G(1), G(9800), retirement);
        await using var db = Owner();
        var drained = await db.Set<SourceCutoverRoleRow>().Where(x => x.ScopeId == G(1) && x.Drained)
            .Select(x => x.RoleName).ToArrayAsync();
        Assert.True(S4Coverage.Exact(retirement, drained));
        Assert.True(S4Coverage.Exact(Roles, await CatalogInventory()));
        var state = await Cutover().InspectAsync(G(1));
        Assert.False(state.ManagedEnabled);
        Assert.False(state.Complete);
        Assert.Equal(15, state.Missing.Length);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SiaGeneratedRolesMatchBeforeAndAfterStaging()
    {
        await StageInventory();
        foreach (var profile in sources.Where(x => Roles.Contains(new Role("review_" + x.Key.ToString().ToLowerInvariant(), true))))
        {
            await using var connection = new NpgsqlConnection(profile.Value);
            await connection.OpenAsync();
            await ReviewPersistencePrivileges.ValidateAsync(connection, schema, profile.Key);
        }
        foreach (var profile in sourceConnections.Where(x => Roles.Contains(new Role("source_" + x.Key.ToString().ToLowerInvariant(), true))))
        {
            await using var connection = new NpgsqlConnection(profile.Value);
            await connection.OpenAsync();
            await SourcePersistencePrivileges.ValidateAsync(connection, schema, profile.Key);
        }
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SiaUndeclaredGeneratedRoleFailsCensus()
    {
        await StageInventory();
        var name = "review_unlisted_" + id;
        roles.Add(name);
        await Sql($"CREATE ROLE \"{name}\" NOLOGIN NOINHERIT");
        Assert.False(S4Coverage.Exact(Roles, await CatalogInventory()));
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SiaRetainedRoleLossFailsCensus()
    {
        await StageInventory();
        await Sql($"ALTER ROLE \"review_stepreader_{id}\" NOLOGIN");
        Assert.False(S4Coverage.Exact(Roles, await CatalogInventory()));
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
    }
}
