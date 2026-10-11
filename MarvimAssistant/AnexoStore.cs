namespace MarvimAssistant;

/// <summary>
/// Guarda os Anexos (imagens) em <c>Anexos/</c> no Vault. Nunca sobrescreve outro arquivo e não deixa arquivo
/// parcial para trás. A pasta do Vault em si nunca é criada.
/// </summary>
public sealed class AnexoStore(string vaultPath)
{
    /// <summary>
    /// Grava o Anexo com o nome-base dado (e " (2)", " (3)"… se já existir) e devolve o caminho a partir da raiz do
    /// Vault, como o Obsidian o escreve num link: <c>Anexos/nome.jpg</c>.
    /// </summary>
    public async Task<string> SaveAsync(string fileStem, string extension, Func<Stream, Task> write, CancellationToken ct)
    {
        if (!Directory.Exists(vaultPath))
            throw new DirectoryNotFoundException($"Vault não encontrado: {vaultPath}");

        var folder = Directory.CreateDirectory(Path.Combine(vaultPath, VaultFiles.AnexosFolder)).FullName;
        var path = await VaultFiles.WriteNewFileAsync(folder, fileStem, extension, write, ct);
        return $"{VaultFiles.AnexosFolder}/{Path.GetFileName(path)}";
    }

    /// <summary>Apaga um Anexo gravado há pouco (a Nota que o mostraria não pôde ser gravada). Melhor esforço.</summary>
    public void DeleteQuietly(string vaultRelativePath) =>
        VaultFiles.DeleteQuietly(Path.Combine(vaultPath, vaultRelativePath));
}
