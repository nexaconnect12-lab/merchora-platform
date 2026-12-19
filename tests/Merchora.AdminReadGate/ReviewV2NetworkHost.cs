using System.Text.Json;
using Merchora.Tests.Live;

namespace Merchora.AdminReadGate;

internal static class ReviewV2NetworkHost
{
    private sealed record Input(string Issuer, string PublicIssuer, string Subject, string CompleterSubject, string Ca, string Database, bool Completions = false, bool Decisions = false);
    internal static async Task<int> Run(string line)
    {
        var input = JsonSerializer.Deserialize<Input>(line, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        await using var fixture = new AsyncFixture(await ReviewV2ApiDatabaseTests.CreateNetworkAsync(input.Issuer, input.PublicIssuer, input.Subject, input.CompleterSubject, Convert.FromBase64String(input.Ca), input.Database, input.Completions, input.Decisions));
        Console.WriteLine(JsonSerializer.Serialize(fixture.Value.NetworkReady));
        while (await Console.In.ReadLineAsync() is { Length: <= 1024 } command)
        {
            var value = JsonSerializer.Deserialize<Dictionary<string, string>>(command);
            if (value?.GetValueOrDefault("command") == "stop") break;
            await fixture.Value.NetworkControlAsync(value?.GetValueOrDefault("command") ?? ""); Console.WriteLine("{\"kind\":\"ok\"}");
        }
        return 0;
    }
    private sealed class AsyncFixture(ReviewV2ApiDatabaseTests value) : IAsyncDisposable
    {
        internal ReviewV2ApiDatabaseTests Value => value;
        public ValueTask DisposeAsync() => new(value.DisposeAsync());
    }
}
