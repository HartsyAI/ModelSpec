using System.Security.Cryptography;

namespace Hartsy.ModelSpec;

/// <summary>Scope is established by the input bytes. A legacy string alone cannot establish it.</summary>
public sealed record FileDigest
{
    public string Hex { get; }
    private FileDigest(byte[] digest) => Hex = Convert.ToHexString(digest).ToLowerInvariant();

    /// <summary>Supply the entire file from its first byte. The caller owns the stream.</summary>
    public static async Task<FileDigest> ComputeAsync(Stream file, CancellationToken cancellationToken = default)
    {
        if (file.CanSeek && file.Position != 0)
            throw new ArgumentException("Expected the start of the file.", nameof(file));
        return new(await SHA256.HashDataAsync(file, cancellationToken));
    }
}

public sealed record TensorDigest
{
    public string WireValue { get; }
    private TensorDigest(byte[] digest) => WireValue = "0x" + Convert.ToHexString(digest).ToLowerInvariant();

    /// <summary>Supply only the validated tensor payload, excluding the length prefix and header.</summary>
    public static async Task<TensorDigest> ComputeAsync(Stream payload, CancellationToken cancellationToken = default)
        => new(await SHA256.HashDataAsync(payload, cancellationToken));
}
