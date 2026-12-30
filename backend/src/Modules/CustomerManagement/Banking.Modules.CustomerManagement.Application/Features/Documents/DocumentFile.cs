using System.Security.Cryptography;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.CustomerManagement.Domain.Customers;

namespace Banking.Modules.CustomerManagement.Application.Features.Documents;

/// <summary>Decides what an upload really is. The client's content type and extension are not trusted.</summary>
internal static class DocumentFile
{
    public static DocumentFileInfo Inspect(string fileName, byte[] content)
    {
        var (contentType, extension) = content.AsSpan() switch
        {
            [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-', ..] => ("application/pdf", ".pdf"),
            [0xFF, 0xD8, 0xFF, ..] => ("image/jpeg", ".jpg"),
            [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => ("image/png", ".png"),
            _ => throw new DomainException(CustomerErrors.InvalidDocument, "Upload a PDF, JPEG or PNG file."),
        };
        return new DocumentFileInfo(SafeName(fileName, extension), contentType, content.Length, Convert.ToHexString(SHA256.HashData(content)));
    }

    /// <summary>Keeps letters, digits and a few separators of the last path segment, with the extension that matches the content.</summary>
    private static string SafeName(string fileName, string extension)
    {
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        var dot = name.LastIndexOf('.');
        var stem = new string([.. (dot > 0 ? name[..dot] : name).Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')]).Trim();
        var max = CustomerDocument.MaxFileNameLength - extension.Length;
        return (stem.Length == 0 ? "document" : stem.Length > max ? stem[..max] : stem) + extension;
    }
}
