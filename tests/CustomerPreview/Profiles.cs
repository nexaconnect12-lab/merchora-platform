using Microsoft.AspNetCore.Http;
using System.Text.Json.Serialization;

namespace Merchora.CustomerFixture;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
record Preferences(int Revision,string Alias,string Address);
sealed class Profiles(string realm)
{
    readonly Dictionary<string,Preferences> saved=[];
    readonly object gate=new();
    public IResult Read(string subject)
    {
        lock(gate)return Results.Ok(new {subject,realm,profile=saved.GetValueOrDefault(subject,new(0,"Explorer","Demo home"))});
    }
    public IResult Save(string subject,Preferences input)
    {
        if(input.Address is not ("Demo home" or "Demo office") ||
            input.Alias is not ("Explorer" or "Collector" or "Traveler"))return Results.BadRequest();
        lock(gate)
        {
            if((saved.GetValueOrDefault(subject)?.Revision??0)!=input.Revision)return Results.Conflict();
            saved[subject]=input with {Revision=input.Revision+1};
            return Read(subject);
        }
    }
}
