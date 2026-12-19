using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Merchora.Tests;

public sealed class ReviewV2CandidateFactory : WebApplicationFactory<Program>
{
    private readonly IReadOnlyDictionary<string,string> profile;
    public ReviewV2CandidateFactory(IReadOnlyDictionary<string,string> profile){this.profile=profile;UseKestrel();}
    public string PrivateOrigin=>Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single(x=>new Uri(x).Port!=new Uri(profile["ReviewV2:CandidateOrigin"]).Port);
    protected override void ConfigureWebHost(IWebHostBuilder builder){
        builder.UseEnvironment("VerificationTesting");builder.UseContentRoot(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../services/platform/Merchora.Api")));
        foreach(var (key,value) in profile)builder.UseSetting(key,value);builder.ConfigureLogging(log=>log.ClearProviders());
    }
}
