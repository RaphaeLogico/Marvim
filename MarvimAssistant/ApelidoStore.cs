using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>
/// Lê os Apelidos de Categoria da nota <c>_apelidos.md</c> na pasta de Hubs. Cada linha <c>chave = Nome</c>
/// diz qual Nome de Hub usar para a Categoria de chave <c>chave</c>. O Marvim só lê essa nota, nunca a escreve,
/// e a lê de novo a cada pedido, para que uma edição feita no Obsidian valha na mensagem seguinte.
/// </summary>
public sealed class ApelidoStore(string vaultPath, ILogger logger)
{
    public static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();

    /// <summary>
    /// Os Apelidos por chave de Categoria. Sem a nota, ou se ela não puder ser lida, devolve nenhum Apelido
    /// (cada Hub usa então o nome da hashtag).
    /// </summary>
    /// <remarks>
    /// Cada linha é dividida no primeiro <c>=</c>. A chave pode vir com ou sem <c>#</c>, e vale sem diferenciar
    /// maiúsculas nem acentos. Se a mesma chave aparece mais de uma vez, vale a última linha. São ignoradas as
    /// linhas sem <c>=</c>, com a chave vazia, ou com um nome que não serve como nome de nota (caracteres
    /// proibidos, ponto no fim, vazio) ou que seria a própria nota de Apelidos.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Read()
    {
        var path = Path.Combine(vaultPath, VaultFiles.HubsFolder, VaultFiles.ApelidosFileName);

        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return None;
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "Não foi possível ler os Apelidos em {Path}; os Hubs usarão o nome da hashtag", path);
            return None;
        }

        var apelidos = new Dictionary<string, string>();
        foreach (var line in lines)
        {
            var separator = line.IndexOf('=');
            if (separator < 0)
                continue;

            var key = Hashtag.KeyOf(line[..separator].Trim().TrimStart('#'));
            var name = line[(separator + 1)..].Trim();
            if (key.Length > 0 && VaultFiles.IsValidNoteName(name) && !IsApelidosNote(name))
                apelidos[key] = name;
        }

        return apelidos;
    }

    /// <summary>Um Hub com o nome da nota de Apelidos se confundiria com ela, então esse nome não vale como Apelido.</summary>
    private static bool IsApelidosNote(string name) =>
        string.Equals(name, Path.GetFileNameWithoutExtension(VaultFiles.ApelidosFileName), StringComparison.OrdinalIgnoreCase);
}
