namespace MarvimAssistant;

/// <summary>Uma ação que o Marvim propôs e só grava depois do toque em Confirmar (ADR 0003).</summary>
public abstract record Confirmacao(DateTimeOffset CriadaEm);

/// <summary>
/// A Conciliação de um Recibo à espera do Confirmar: a lista escolhida (o tipo e o <c>criada_em</c> dela em segundos Unix, para não
/// gravar numa lista nova que nasceu depois), o Anexo já guardado, os Itens pendentes que a IA viu (a posição de cada
/// <see cref="CompraCasada"/> é nesta lista) e o que ela leu.
/// </summary>
public sealed record ConfirmacaoDeRecibo(
    DateTimeOffset CriadaEm, TipoDeLista Tipo, long ListaCriadaEm, string Anexo, IReadOnlyList<string> Pendentes, LeituraDoRecibo Leitura) : Confirmacao(CriadaEm);

/// <summary>
/// O que o Marvim entendeu de uma mensagem de voz, à espera do Confirmar: a data da mensagem (a Nota usa a data dela), a fala que a prévia
/// mostrou (com as correções encadeadas, se houve) e a intenção já efetiva, a que será gravada. Num Lembrete, <paramref name="Horario"/> é o
/// horário resolvido uma vez, na prévia: o que o usuário viu é o que vale no Confirmar (senão "às 15h" que passou nesse meio tempo viraria
/// amanhã sem aviso).
/// </summary>
public sealed record ConfirmacaoDeVoz(
    DateTimeOffset CriadaEm, DateTime MessageDateUtc, string Fala, Intencao Intencao, HorarioResolvido? Horario = null) : Confirmacao(CriadaEm);

/// <summary>
/// Guarda as Confirmações em memória (ADR 0003), pelo id da mensagem do usuário que as originou. Não sobrevivem a um reinício e expiram
/// depois de <see cref="Validade"/>: um toque num botão sem Confirmação não grava nada. Seguro entre threads.
/// </summary>
public sealed class ConfirmacoesStore(TimeProvider timeProvider)
{
    public static readonly TimeSpan Validade = TimeSpan.FromHours(24);

    private readonly object _gate = new();
    private readonly Dictionary<int, Confirmacao> _items = [];

    /// <summary>Guarda a Confirmação, no lugar de outra que a mesma mensagem já tivesse. As expiradas são descartadas aqui.</summary>
    public void Guardar(int messageId, Confirmacao confirmacao)
    {
        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            foreach (var expired in _items.Where(i => Expirada(i.Value, now)).Select(i => i.Key).ToList())
                _items.Remove(expired);

            _items[messageId] = confirmacao;
        }
    }

    /// <summary>A Confirmação da mensagem se existe, não expirou e é do tipo pedido; senão null.</summary>
    public T? Obter<T>(int messageId) where T : Confirmacao
    {
        lock (_gate)
        {
            if (!_items.TryGetValue(messageId, out var confirmacao))
                return null;

            if (Expirada(confirmacao, timeProvider.GetUtcNow()))
            {
                _items.Remove(messageId);
                return null;
            }

            return confirmacao as T;
        }
    }

    /// <summary>Tira a Confirmação do armazém; false se não havia.</summary>
    public bool Remover(int messageId)
    {
        lock (_gate)
            return _items.Remove(messageId);
    }

    private static bool Expirada(Confirmacao confirmacao, DateTimeOffset now) => now - confirmacao.CriadaEm >= Validade;
}
