using System.Text;

namespace MarvimAssistant;

/// <summary>Como o Marvim enxerga o Vault: as pastas e arquivos que conhece e utilitários de arquivo compartilhados.</summary>
public static class VaultFiles
{
    public const string InboxFolder = "inbox";
    public const string HubsFolder = "Hubs";

    /// <summary>A nota, dentro da pasta de Hubs, onde o usuário define os Apelidos. O Marvim nunca a escreve.</summary>
    public const string ApelidosFileName = "_apelidos.md";

    /// <summary>Caracteres inválidos num nome de arquivo do Windows ou que quebram Wikilinks no Obsidian.</summary>
    public const string ForbiddenNameChars = "\\/:*?\"<>|#^[]";

    /// <summary>Diz se o texto serve como nome de nota: sem caracteres proibidos nem de controle, e sem ponto no fim.</summary>
    public static bool IsValidNoteName(string name) =>
        name.Length > 0
        && !name.EndsWith('.')
        && name.All(c => !char.IsControl(c) && !ForbiddenNameChars.Contains(c));

    public static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Falhas esperadas ao mexer em arquivos: disco, permissão, ou um nome que o sistema não aceita.</summary>
    public static bool IsFileSystemError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    /// <summary>Apaga o arquivo se der; o erro original é o que importa, então falhas aqui são ignoradas.</summary>
    public static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            // Melhor esforço.
        }
    }
}
