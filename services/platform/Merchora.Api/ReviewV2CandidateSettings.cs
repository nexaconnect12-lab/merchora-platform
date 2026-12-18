using System.Security.Cryptography.X509Certificates;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Npgsql;

namespace Merchora.Api;

public sealed record ReviewV2CandidateSettings(ReviewV2SecuritySettings Private,string Origin,string Connection,string ClientSecret,string ProofKey,string StateKey,byte[] Ca)
{
    public override string ToString()=>nameof(ReviewV2CandidateSettings);
    public static ReviewV2CandidateSettings? Read(IConfiguration config,IHostEnvironment environment)
    {
        if(!config.GetValue<bool>("ReviewV2:CandidateBrokerEnabled")){
            if(new[]{"CandidateOrigin","CandidateSecret","CandidateProofKey","CandidateStateKey","CandidateCa"}.Any(k=>!string.IsNullOrEmpty(config["ReviewV2:"+k]))||
                !string.IsNullOrEmpty(config.GetConnectionString("ReviewV2CandidateBroker")))throw new InvalidOperationException("Dangling candidate profile.");
            return null;
        }
        try{
            if(config.GetValue<bool>("ReviewV2:SecurityEnabled")||config.GetValue<bool>("ReviewV2:SecurityTransitionsEnabled")||
                !string.IsNullOrEmpty(config.GetConnectionString("ReviewV2Lifecycle"))||!string.IsNullOrEmpty(config["ReviewV2:SecurityProofKey"]))throw new InvalidOperationException();
            var clone=new ConfigurationBuilder().AddConfiguration(config).AddInMemoryCollection(new Dictionary<string,string?>{["ReviewV2:SecurityEnabled"]="true"}).Build();
            var settings=ReviewV2SecuritySettings.Read(clone,environment)!;
            var origin=config["ReviewV2:CandidateOrigin"]??"";var secret=config["ReviewV2:CandidateSecret"]??"";var key=config["ReviewV2:CandidateProofKey"]??"";var stateKey=config["ReviewV2:CandidateStateKey"]??"";
            if(!Uri.TryCreate(origin,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="localhost"||uri.Port<=1024||origin!=uri.GetLeftPart(UriPartial.Authority)||
                uri.Port==settings.Port||!ReviewV2Syntax.Digest(secret)||!ReviewV2Syntax.Digest(key)||!ReviewV2Syntax.Digest(stateKey)||
                new[]{secret,key,stateKey,settings.CertificatePassword}.Distinct(StringComparer.Ordinal).Count()!=4)throw new InvalidOperationException();
            var connection=new NpgsqlConnectionStringBuilder(config.GetConnectionString("ReviewV2CandidateBroker")??"");var read=new NpgsqlConnectionStringBuilder(settings.Reader);
            if(connection.Host!=read.Host||connection.Port!=read.Port||connection.Database!=read.Database||connection.SearchPath!=read.SearchPath||
                connection.Username!="review_brokeracquisitionv2_"+settings.FixtureId||connection.Password is not {Length:64} password||!password.All(char.IsAsciiHexDigit)||
                connection.IncludeErrorDetail||connection.LogParameters||!string.IsNullOrEmpty(connection.Options))throw new InvalidOperationException();
            var ca=Convert.FromBase64String(config["ReviewV2:CandidateCa"]??"");if(ca.Length is <100 or >8192)throw new InvalidOperationException();
            using var certificate=X509CertificateLoader.LoadCertificate(ca);
            connection.Pooling=false;connection.Timeout=2;connection.CommandTimeout=5;
            return new(settings,origin,connection.ConnectionString,secret,key,stateKey,ca);
        }catch{throw new InvalidOperationException("Only the owned generated candidate broker profile is supported.");}
    }
}
