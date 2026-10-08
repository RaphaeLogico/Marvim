using Microsoft.Extensions.Logging;

namespace MarvimAssistant;

/// <summary>
/// Garante que cada Categoria tenha um Hub no Vault. Cria um Hub mínimo quando nenhuma nota com aquele nome
/// existe em lugar nenhum do Vault, e depois de criado nunca mais o abre para escrita: o Hub é do usuário.
/// Tudo aqui é de melhor esforço: uma falha vai para o log e nunca impede a Nota.
/// </summary>
public sealed class HubStore(string vaultPath, ILogger logger)
{
    /// <summary>Cria os Hubs que faltam e devolve os nomes dos que acabou de criar.</summary>
    public IReadOnlyList<string> EnsureExist(IReadOnlyList<string> hubNames)
    {
        var created = new List<string>();
        if (hubNames.Count == 0)
            return created;

        HashSet<string> existing;
        try
        {
            existing = NamesOfExistingNotas();
        }
        catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "Não foi possível procurar os Hubs no Vault; nenhum Hub foi criado");
            return created;
        }

        foreach (var hubName in hubNames.Where(name => !existing.Contains(name)))
        {
            try
            {
                if (TryCreate(hubName))
                    created.Add(hubName);
            }
            catch (Exception ex) when (VaultFiles.IsFileSystemError(ex))
            {
                logger.LogWarning(ex, "Não foi possível criar o Hub {HubName}", hubName);
            }
        }

        return created;
    }

    /// <summary>
    /// Os nomes (sem extensão, sem diferenciar maiúsculas) de todas as notas do Vault. Ignora pastas ocultas
    /// (<c>.obsidian</c>, <c>.trash</c>…).
    /// </summary>
    private HashSet<string> NamesOfExistingNotas()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };

        foreach (var file in Directory.EnumerateFiles(vaultPath, "*.md", options))
        {
            var insideHiddenFolder = Path.GetRelativePath(vaultPath, file)
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => segment.StartsWith('.'));
            if (!insideHiddenFolder)
                names.Add(Path.GetFileNameWithoutExtension(file));
        }

        return names;
    }

    /// <summary>Cria o Hub sem nunca sobrescrever. Devolve false se o arquivo já existia.</summary>
    private bool TryCreate(string hubName)
    {
        var folder = Directory.CreateDirectory(Path.Combine(vaultPath, VaultFiles.HubsFolder));
        var path = Path.Combine(folder.FullName, $"{hubName}.md");

        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        }
        catch (IOException) when (File.Exists(path))
        {
            return false;
        }

        try
        {
            using (stream)
            using (var writer = new StreamWriter(stream, VaultFiles.Utf8NoBom))
                writer.Write($"---\ntags: [hub]\n---\n\n# {hubName}\n");

            return true;
        }
        catch
        {
            VaultFiles.DeleteQuietly(path);
            throw;
        }
    }
}
