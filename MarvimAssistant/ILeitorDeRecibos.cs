namespace MarvimAssistant;

/// <summary>
/// Como o bot lê a foto de um Recibo. A porta esconde a IA de visão (provedor, modelo, prompt, JSON): nos testes é uma leitura pronta.
/// Devolve tipos do domínio e lança exceção se não conseguiu (rede, timeout, <see cref="RespostaDaIAInvalidaException"/>, ou
/// <see cref="IANaoConfiguradaException"/> sem chave de API).
/// </summary>
public interface ILeitorDeRecibos
{
    /// <summary>Se o leitor lê um Recibo em PDF (um cupom digital). O handler avisa o usuário antes de baixar o arquivo quando não lê.</summary>
    bool AceitaPdf { get; }

    /// <param name="imagem">A foto do Recibo.</param>
    /// <param name="mimeType">O tipo da imagem (<c>image/jpeg</c>, <c>image/png</c>…).</param>
    /// <param name="pendentes">Os Itens pendentes da Lista de Compras; o <see cref="CompraCasada.Item"/> da leitura é a posição nesta lista.</param>
    Task<LeituraDoRecibo> LerAsync(Stream imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken ct);
}
