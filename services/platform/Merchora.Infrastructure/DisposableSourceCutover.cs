using System.Text.Json;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Merchora.Infrastructure;

// Fixture-owner tool only. Never registered in an API, service container, BFF or worker.
// Quarantine persists before retirement; no failure/retry can enable or silently undo it.
public sealed class DisposableSourceCutover
{
    private readonly string connection,schema,id;
    public DisposableSourceCutover(string connection){var c=new NpgsqlConnectionStringBuilder(connection);schema=c.SearchPath??"";var match=Regex.Match(schema,"^review_it_([a-f0-9]{32})$");
        if(!match.Success||c.Host!="127.0.0.1"||c.Port<=1024||c.Database!="admin_disposable"||c.Username!="postgres"||c.IncludeErrorDetail||c.LogParameters||!string.IsNullOrEmpty(c.Options))throw new ArgumentException("Owned disposable migration profile required.");
        id=match.Groups[1].Value;c.Pooling=false;c.Timeout=2;c.CommandTimeout=5;this.connection=c.ConnectionString;}
    private PlatformDbContext Db()=>new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connection).Options);
    private bool Retirable(string name)=>name.EndsWith("_"+id,StringComparison.Ordinal)&&
        (Enum.GetValues<ReviewStorageRole>().Any(x=>name=="review_"+x.ToString().ToLowerInvariant()+"_"+id)||
         new[]{"source_admission_","source_authentication_","source_acquisition_","source_reader_","source_materializer_","source_auditreader_","verification_reader_","verification_writer_","verification_receipt_","review_private_session_","review_private_broker_","review_private_source_","review_private_outbox_"}.Any(p=>name==p+id));
    public async Task StageAsync(Guid scope,Guid run,IEnumerable<string> retire,CancellationToken ct=default){
        var roles=retire.Take(65).Order(StringComparer.Ordinal).ToArray();if(scope==Guid.Empty||run==Guid.Empty||roles.Length is <1 or >64||roles.Distinct().Count()!=roles.Length||roles.Any(x=>!Retirable(x)))throw new ArgumentException("Finite exact owned retirement inventory required.");
        var digest=SourceStorageCodec.Hash(JsonSerializer.Serialize(new{format=SourceCutoverInventory.Version,scope,run,roles}));
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(15));ct=timeout.Token;
        // Serialize the complete schema-wide retirement, including PostgreSQL catalog DDL
        // and connection draining after the marker transaction has committed.
        await using var serialization=new NpgsqlConnection(connection);await serialization.OpenAsync(ct);
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_lock(hashtextextended(@key,0))",serialization)){
            gate.Parameters.AddWithValue("key","source-cutover-stage/"+schema);await gate.ExecuteNonQueryAsync(ct);
        }
        await using(var db=Db()){
            await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"source-cutover/"+schema+"/"+scope.ToString("D")},0))",ct);
            var current=await db.Set<SourceManagedScopeRow>().SingleOrDefaultAsync(x=>x.ScopeId==scope,ct);
            if(current is not null){if(current.RunId!=run||current.Digest!=digest||current.Enabled)throw new InvalidOperationException("Cutover binding conflict.");}
            else{
                db.Add(new SourceManagedScopeRow{ScopeId=scope,RunId=run,Digest=digest,RecordedAt=new(DateTimeOffset.UtcNow.UtcTicks/10*10,TimeSpan.Zero)});
                foreach(var role in roles)db.Add(new SourceCutoverRoleRow{ScopeId=scope,RoleName=role,Digest=SourceStorageCodec.Hash("source-retired-role/1/"+schema+"/"+role)});
                await db.SaveChangesAsync(ct);
                // schema is an exact regex-validated fixture identifier; digest is local SHA-256 hex.
                await using var comment=new NpgsqlCommand($"COMMENT ON SCHEMA \"{schema}\" IS '{SourceCutoverFence.Prefix}{digest}'",(NpgsqlConnection)db.Database.GetDbConnection(),(NpgsqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction());await comment.ExecuteNonQueryAsync(ct);
            }
            await db.Database.CurrentTransaction!.CommitAsync(ct);
        }
        await using(var c=new NpgsqlConnection(connection)){
            await c.OpenAsync(ct);await using(var tx=await c.BeginTransactionAsync(ct)){
                foreach(var role in roles){
                    await using var check=new NpgsqlCommand("SELECT NOT (rolsuper OR rolcreaterole OR rolcreatedb OR rolreplication OR rolbypassrls OR rolinherit) AND NOT EXISTS(SELECT 1 FROM pg_auth_members WHERE member=r.oid) AND NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspowner=r.oid) AND NOT EXISTS(SELECT 1 FROM pg_class WHERE relowner=r.oid) FROM pg_roles r WHERE rolname=@role",c,tx);check.Parameters.AddWithValue("role",role);if(await check.ExecuteScalarAsync(ct) is not true)throw new InvalidOperationException("Unsafe retired role.");
                    var tables=new List<(string Name,string Columns)>();
                    await using(var columns=new NpgsqlCommand("SELECT c.relname,string_agg(quote_ident(a.attname),',' ORDER BY a.attnum) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace JOIN pg_attribute a ON a.attrelid=c.oid AND a.attnum>0 AND NOT a.attisdropped WHERE n.nspname=@schema AND c.relkind IN ('r','p','v') GROUP BY c.relname",c,tx)){
                        columns.Parameters.AddWithValue("schema",schema);await using var reader=await columns.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct))tables.Add((reader.GetString(0),reader.GetString(1)));
                    }
                    var sql=$"ALTER ROLE \"{role}\" NOLOGIN; REVOKE ALL ON ALL TABLES IN SCHEMA \"{schema}\" FROM \"{role}\"; REVOKE ALL ON ALL SEQUENCES IN SCHEMA \"{schema}\" FROM \"{role}\"; REVOKE ALL ON ALL FUNCTIONS IN SCHEMA \"{schema}\" FROM \"{role}\"; REVOKE ALL ON SCHEMA \"{schema}\" FROM \"{role}\";";
                    foreach(var table in tables)sql+=$"REVOKE ALL ({table.Columns}) ON TABLE \"{schema}\".\"{table.Name.Replace("\"","\"\"",StringComparison.Ordinal)}\" FROM \"{role}\";";
                    await using var revoke=new NpgsqlCommand(sql,c,tx);await revoke.ExecuteNonQueryAsync(ct);
                }
                await tx.CommitAsync(ct);
            }
            foreach(var role in roles){
                for(var attempt=0;;attempt++){
                    await using var kill=new NpgsqlCommand("SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE usename=@role AND datname=current_database() AND pid<>pg_backend_pid()",c);kill.Parameters.AddWithValue("role",role);await kill.ExecuteNonQueryAsync(ct);
                    await using var remaining=new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE usename=@role AND datname=current_database()",c);remaining.Parameters.AddWithValue("role",role);if((long)(await remaining.ExecuteScalarAsync(ct))! ==0)break;
                    if(attempt>=40)throw new InvalidOperationException("Owned retired sessions have not drained.");await Task.Delay(25,ct);
                }
                if(!await RoleFenced(c,role,ct))throw new InvalidOperationException("Role fence incomplete.");
            }
        }
        await using(var db=Db()){await db.Set<SourceCutoverRoleRow>().Where(x=>x.ScopeId==scope&&!x.Drained).ExecuteUpdateAsync(x=>x.SetProperty(r=>r.Drained,true),ct);}
    }
    private async Task<bool> RoleFenced(NpgsqlConnection c,string role,CancellationToken ct){
        await using var q=new NpgsqlCommand("SELECT NOT rolcanlogin AND NOT has_schema_privilege(r.oid,@schema,'USAGE,CREATE') AND NOT EXISTS(SELECT 1 FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace WHERE n.nspname=@schema AND has_function_privilege(r.oid,p.oid,'EXECUTE')) AND NOT EXISTS(SELECT 1 FROM pg_stat_activity WHERE usename=r.rolname AND datname=current_database()) AND NOT EXISTS(SELECT 1 FROM pg_class t JOIN pg_namespace n ON n.oid=t.relnamespace JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum>0 AND NOT a.attisdropped WHERE n.nspname=@schema AND t.relkind IN ('r','p','v') AND (has_table_privilege(r.oid,t.oid,'SELECT,INSERT,UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER') OR has_column_privilege(r.oid,t.oid,a.attnum,'SELECT,INSERT,UPDATE,REFERENCES'))) FROM pg_roles r WHERE rolname=@role",c);
        q.Parameters.AddWithValue("role",role);q.Parameters.AddWithValue("schema",schema);return await q.ExecuteScalarAsync(ct) is true;
    }
    public async Task ObserveAsync(Guid scope,SourcePathObservation observation,CancellationToken ct=default){
        if(!Enum.IsDefined(observation.Path)||observation.Actions!=SourceCutoverInventory.Required(observation.Path)||observation.Disposition is not(SourcePathDisposition.Guarded or SourcePathDisposition.Fenced)||!SourceAdmissionRules.Digest(observation.EvidenceDigest))throw new ArgumentException("Complete bounded path observation required.");
        await using var db=Db();var existing=await db.Set<SourceCutoverEvidenceRow>().SingleOrDefaultAsync(x=>x.ScopeId==scope&&x.Path==(int)observation.Path,ct);
        if(existing is not null){if(existing.Actions!=(int)observation.Actions||existing.Disposition!=(int)observation.Disposition||existing.Digest!=observation.EvidenceDigest)throw new InvalidOperationException("Immutable observation conflict.");return;}
        db.Add(new SourceCutoverEvidenceRow{ScopeId=scope,Path=(int)observation.Path,Actions=(int)observation.Actions,Disposition=(int)observation.Disposition,Digest=observation.EvidenceDigest});await db.SaveChangesAsync(ct);
    }
    public async Task<SourceCutoverReadiness> InspectAsync(Guid scope,CancellationToken ct=default){
        await using var db = Db();
        await db.Database.OpenConnectionAsync(ct);
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var marker=await db.Set<SourceManagedScopeRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.ScopeId==scope,ct);var rows=await db.Set<SourceCutoverEvidenceRow>().AsNoTracking().Where(x=>x.ScopeId==scope).ToArrayAsync(ct);
        var evaluated=SourceCutoverInventory.Evaluate(rows.Select(x=>new SourcePathObservation((SourceDepPath)x.Path,(SourcePathAction)x.Actions,(SourcePathDisposition)x.Disposition,x.Digest)));
        var roles=await db.Set<SourceCutoverRoleRow>().AsNoTracking().Where(x=>x.ScopeId==scope).ToArrayAsync(ct);var fenced=roles.Length>0&&roles.All(x=>x.Drained);
        foreach (var role in roles) fenced &= await RoleFenced(connection, role.RoleName, ct);
        fenced&=await SourceCutoverFence.Quarantined(connection,schema,ct);
        return evaluated with{Complete=marker is not null&&!marker.Enabled&&fenced&&evaluated.Complete};
    }
    public async Task BindAsync(ReviewAuthority authority,SourceAdmissionProposal admission,ReviewV2PrivateCodec codec,CancellationToken ct=default){
        var d=admission.Bundle.Dependencies;if(d.Target.Actor!=authority.Actor||d.Target.ScopeId!=authority.ScopeId||d.Target.EnrollmentId!=authority.EnrollmentId||d.Target.Generation!=authority.Generation||d.Target.Human.Reference!=authority.HumanReference)throw new ArgumentException("Exact source/reviewer binding required.");
        await using var db=Db();db.Add(new SourceParticipantBindingRow{ScopeId=authority.ScopeId,ActorHash=SourceStorageCodec.ActorHash(authority.Actor),EnrollmentId=authority.EnrollmentId,Generation=authority.Generation,AdmissionId=admission.Bundle.Id,
            Ciphertext=SourceStorageCodec.Seal(codec,"participant/"+authority.ScopeId.ToString("D")+"/"+SourceStorageCodec.ActorHash(authority.Actor),d)});await db.SaveChangesAsync(ct);
    }
}
