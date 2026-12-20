using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Merchora.Infrastructure;

// No key provisioning or runtime registration. A separately supplied purpose key never decrypts another store's envelope.
public sealed class ReviewV2PrivateCodec
{
    private readonly byte[] key;
    private readonly string purpose;
    internal bool IsProofKey => purpose == "proof";
    public ReviewV2PrivateCodec(byte[] masterKey, string purpose)
    {
        if (masterKey is not { Length: 32 } || purpose is not ("session" or "proof")) throw new ArgumentException("Explicit separate private key/purpose required.");
        key = HMACSHA256.HashData(masterKey, Encoding.UTF8.GetBytes("merchora-review-v2/private/2/" + purpose)); this.purpose = purpose;
    }
    public string Seal<T>(string binding, T value)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value); if (bytes.Length > 24000) throw new ArgumentException("Bounded private payload required.");
        var nonce = RandomNumberGenerator.GetBytes(12); var cipher = new byte[bytes.Length]; var tag = new byte[16];
        try { using var aes = new AesGcm(key, 16); aes.Encrypt(nonce, bytes, cipher, tag, Encoding.UTF8.GetBytes(purpose + "/2/" + binding)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        return Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }
    public T Open<T>(string binding, string ciphertext)
    {
        if (ciphertext.Length > 40000) throw new InvalidOperationException("Invalid private envelope.");
        var bytes = Convert.FromBase64String(ciphertext); if (bytes.Length is < 29 or > 24028) throw new InvalidOperationException("Invalid private envelope.");
        var plain = new byte[bytes.Length - 28];
        try
        {
            using var aes = new AesGcm(key, 16); aes.Decrypt(bytes.AsSpan(0, 12), bytes.AsSpan(28), bytes.AsSpan(12, 16), plain, Encoding.UTF8.GetBytes(purpose + "/2/" + binding));
            return JsonSerializer.Deserialize<T>(plain) ?? throw new InvalidOperationException("Invalid private envelope.");
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    public override string ToString() => nameof(ReviewV2PrivateCodec);
}
