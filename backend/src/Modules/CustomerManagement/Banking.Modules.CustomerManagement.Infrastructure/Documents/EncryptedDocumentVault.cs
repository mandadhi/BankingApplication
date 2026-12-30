using System.Security.Cryptography;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.CustomerManagement.Infrastructure.Documents;

/// <summary>An uploaded file, encrypted. Kept in its own table so that reading metadata never loads files.</summary>
internal sealed class CustomerDocumentContent(Guid documentId, byte[] nonce, byte[] tag, byte[] ciphertext)
{
    public Guid DocumentId { get; private set; } = documentId;

    public byte[] Nonce { get; private set; } = nonce;

    public byte[] Tag { get; private set; } = tag;

    public byte[] Ciphertext { get; private set; } = ciphertext;
}

/// <summary>AES-256-GCM. The document id is authenticated with the file, so a file moved to another document fails to open.</summary>
internal sealed class DocumentCipher
{
    private const int KeyBytes = 32;
    private readonly byte[]? _key;

    private DocumentCipher(byte[]? key) => _key = key;

    /// <summary>An empty setting switches documents off; an invalid one is a configuration error.</summary>
    public static DocumentCipher FromBase64(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return new DocumentCipher(null);
        }

        var bytes = new byte[KeyBytes];
        return Convert.TryFromBase64String(key, bytes, out var written) && written == KeyBytes
            ? new DocumentCipher(bytes)
            : throw new InvalidOperationException("Modules:CustomerManagement:DocumentEncryptionKey must be base64 of exactly 32 random bytes.");
    }

    public CustomerDocumentContent Encrypt(Guid documentId, byte[] content)
    {
        using var aes = Create();
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var tag = new byte[AesGcm.TagByteSizes.MaxSize];
        var ciphertext = new byte[content.Length];
        aes.Encrypt(nonce, content, ciphertext, tag, documentId.ToByteArray());
        return new CustomerDocumentContent(documentId, nonce, tag, ciphertext);
    }

    public byte[] Decrypt(CustomerDocumentContent stored)
    {
        using var aes = Create();
        var content = new byte[stored.Ciphertext.Length];
        aes.Decrypt(stored.Nonce, stored.Ciphertext, stored.Tag, content, stored.DocumentId.ToByteArray());
        return content;
    }

    private AesGcm Create() => _key is null
        ? throw new DependencyUnavailableException("DocumentVault", "Document storage is not set up. Contact the bank.")
        : new AesGcm(_key, AesGcm.TagByteSizes.MaxSize);
}

internal sealed class EncryptedDocumentVault(CustomerManagementDbContext db, DocumentCipher cipher) : IDocumentVault
{
    public void Store(Guid documentId, byte[] content) => db.DocumentContents.Add(cipher.Encrypt(documentId, content));

    public async Task<byte[]> ReadAsync(Guid documentId, CancellationToken cancellationToken) =>
        cipher.Decrypt(await db.DocumentContents.AsNoTracking().SingleAsync(c => c.DocumentId == documentId, cancellationToken));
}
