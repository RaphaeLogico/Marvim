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
