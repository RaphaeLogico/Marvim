namespace MarvimAssistant;

/// <summary>
/// Que extensão dar ao Anexo de uma imagem enviada "como arquivo". O nome do arquivo e o tipo vêm do remetente, então
/// nada deles vai para o Vault sem passar por aqui: só entram extensões de imagem conhecidas.
/// </summary>
public static class ExtensaoDeImagem
{
    /// <summary>A extensão quando nem o nome nem o tipo dizem qual é o formato.</summary>
    public const string Unknown = ".img";

    /// <summary>A extensão da foto comprimida, que o Telegram sempre entrega como JPEG.</summary>
    public const string Photo = ".jpg";

    /// <summary>A extensão e o tipo de um Recibo em PDF (um cupom digital): não é imagem, mas segue o mesmo caminho do Recibo.</summary>
    public const string Pdf = ".pdf";

    public const string PdfMimeType = "application/pdf";

    /// <summary>Os formatos que o Marvim guarda como imagem: o tipo MIME e as extensões aceitas (a primeira é a que o tipo recebe).</summary>
    private static readonly (string MimeType, string[] Extensions)[] Formats =
    [
        ("image/jpeg", [".jpg", ".jpeg"]),
        ("image/png", [".png"]),
        ("image/gif", [".gif"]),
        ("image/webp", [".webp"]),
        ("image/heic", [".heic"]),
        ("image/heif", [".heif"]),
        ("image/bmp", [".bmp"]),
        ("image/tiff", [".tiff", ".tif"]),
        ("image/avif", [".avif"]),
    ];

    private static readonly HashSet<string> KnownExtensions =
        new(Formats.SelectMany(format => format.Extensions), StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> ByMimeType =
        Formats.ToDictionary(format => format.MimeType, format => format.Extensions[0], StringComparer.OrdinalIgnoreCase);

    /// <summary>Diz se o tipo MIME é de uma imagem (<c>image/…</c>).</summary>
    public static bool IsImage(string? mimeType) =>
        mimeType is not null && mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && mimeType.Length > "image/".Length;

    /// <summary>Diz se o tipo MIME é de um PDF.</summary>
    public static bool IsPdf(string? mimeType) => string.Equals(mimeType, PdfMimeType, StringComparison.OrdinalIgnoreCase);

    /// <summary>O tipo MIME de uma extensão guardada (<c>.jpg</c>, <c>.pdf</c>), ou null se não é uma extensão de imagem nem de PDF conhecida.</summary>
    public static string? MimeTypeFor(string extension) =>
        string.Equals(extension, Pdf, StringComparison.OrdinalIgnoreCase) ? PdfMimeType : Formats.FirstOrDefault(format => format.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase)).MimeType;

    /// <summary>Diz se a IA de visão lê o formato: JPEG, PNG, WebP e GIF. HEIC, TIFF e os outros ela recusa.</summary>
    public static bool AceitaPelaIA(string? mimeType) =>
        mimeType is not null && mimeType.ToLowerInvariant() is "image/jpeg" or "image/png" or "image/webp" or "image/gif";

    /// <summary>
    /// A extensão do nome do arquivo, em minúsculas, se for de imagem; senão a do tipo MIME; senão <see cref="Unknown"/>.
    /// </summary>
    public static string For(string? fileName, string mimeType)
    {
        var fromName = fileName is null ? "" : Path.GetExtension(fileName);
        if (KnownExtensions.Contains(fromName))
            return fromName.ToLowerInvariant();

        return ByMimeType.TryGetValue(mimeType, out var fromType) ? fromType : Unknown;
    }
}
