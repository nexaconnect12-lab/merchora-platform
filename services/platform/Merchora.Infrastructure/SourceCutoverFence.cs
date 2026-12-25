using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

internal static class SourceCutoverFence
{
    internal const string Prefix="merchora-source-quarantine/1/";
    // Namespace metadata is readable without granting legacy roles access to private source tables.
    // It is a deny-only companion to the immutable scoped ledger, set by the disposable owner tool.
    internal static async Task<bool> Quarantined(NpgsqlConnection connection,string schema,CancellationToken ct){
        await using var query=new NpgsqlCommand("SELECT COALESCE(obj_description(oid,'pg_namespace'),'') LIKE @prefix FROM pg_namespace WHERE nspname=@schema",connection);
        query.Parameters.AddWithValue("schema",schema);query.Parameters.AddWithValue("prefix",Prefix+"%");return await query.ExecuteScalarAsync(ct) is true;
    }
    internal static async Task<bool> Quarantined(PlatformDbContext db,CancellationToken ct){
        if(!db.Database.IsNpgsql())return false;
        var connection=(NpgsqlConnection)db.Database.GetDbConnection();var schema=new NpgsqlConnectionStringBuilder(connection.ConnectionString).SearchPath??"public";
        return await Quarantined(connection,schema,ct);
    }
}
