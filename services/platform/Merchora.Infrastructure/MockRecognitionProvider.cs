using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Infrastructure;

public sealed class MockRecognitionProvider : IProductRecognitionProvider
{
    public Task<RecognitionResult> RecognizeAsync(MediaAsset asset, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // No invented brand, model or specification. Repeatable and free of external calls.
        return Task.FromResult(new RecognitionResult(new Dictionary<string, ProductFact>
        {
            ["name"] = new("Unidentified product", Provenance.AiSuggested, "deterministic-development-mock")
        }, true, new("mock", "deterministic-v1", TimeSpan.Zero, 0m, "SGD", null, 1, null)));
    }
}
