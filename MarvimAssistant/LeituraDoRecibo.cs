namespace MarvimAssistant;

/// <summary>Uma linha do Recibo que casou com um Item pendente da lista: a posição do Item entre os pendentes enviados e o valor pago.</summary>
public sealed record CompraCasada(int Item, long ValorCentimos);

/// <summary>Uma linha do Recibo que não estava na lista: o nome legível que a IA deu e o valor pago.</summary>
public sealed record CompraExtra(string Nome, long ValorCentimos);

/// <summary>
/// O que a IA leu de um Recibo, já validado: os produtos que casaram com Itens pendentes, os que não estavam na lista, os descontos e o
/// total. É o tipo do domínio: nenhum JSON passa daqui para dentro.
/// </summary>
/// <param name="Legivel">Se foi possível ler o Recibo; se não, só <see cref="Motivo"/> tem sentido.</param>
/// <param name="Motivo">Por que o Recibo não pôde ser lido (só quando não é legível).</param>
/// <param name="Casadas">Os Itens pendentes que o Recibo comprou, por posição crescente; várias linhas do mesmo Item já vêm somadas.</param>
/// <param name="Extras">As compras que não estavam na lista, na ordem do Recibo.</param>
/// <param name="DescontosCentimos">A soma das linhas negativas (zero ou negativa).</param>
/// <param name="SomaCentimos">A soma de todas as linhas do Recibo, descontos incluídos.</param>
/// <param name="TotalCentimos">O total pago: o que o Recibo diz, ou a soma das linhas se ele não disse (<see cref="TotalCalculado"/>).</param>
/// <param name="TotalCalculado">O total não veio do Recibo e foi calculado pela soma das linhas.</param>
public sealed record LeituraDoRecibo(
    bool Legivel,
    string? Motivo,
    IReadOnlyList<CompraCasada> Casadas,
    IReadOnlyList<CompraExtra> Extras,
    long DescontosCentimos,
    long SomaCentimos,
    long TotalCentimos,
    bool TotalCalculado)
{
    /// <summary>O total impresso no Recibo não bate com a soma das linhas: a leitura pode ter errado um valor ou uma linha.</summary>
    public bool SomaDiverge => !TotalCalculado && SomaCentimos != TotalCentimos;

    public static LeituraDoRecibo Ilegivel(string motivo) => new(false, motivo, [], [], 0, 0, 0, true);
}

/// <summary>
/// A resposta da IA não segue o contrato (não é JSON, está truncada, falta um campo, um valor tem o tipo errado). Conta como falha da
/// IA: o handler tenta de novo, como numa falha de rede.
/// </summary>
public sealed class RespostaDaIAInvalidaException(string message, Exception? inner = null) : Exception(message, inner);
