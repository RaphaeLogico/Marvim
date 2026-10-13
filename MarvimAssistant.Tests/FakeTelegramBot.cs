using System.Reflection;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace MarvimAssistant.Tests;

/// <summary>
/// Um <see cref="ITelegramBotClient"/> falso para o worker: entrega os updates combinados, guarda cada requisição que o worker
/// faz (na ordem), responde com valores vazios e pode fazer uma requisição lançar. Quando os updates acabam, desliga o worker.
/// </summary>
/// <remarks>Não é <c>sealed</c> porque o <see cref="DispatchProxy"/> gera uma subclasse dele para implementar a interface.</remarks>
public class FakeTelegramBot : DispatchProxy
{
    private readonly Queue<Update[]> _batches = new();
    private readonly List<object> _requests = [];

    /// <summary>Cancelado quando o worker pede mais updates e não há mais nenhum: o teste pode então parar o worker.</summary>
    public CancellationTokenSource Shutdown { get; } = new();

    /// <summary>Cada requisição feita ao Telegram, na ordem (as buscas de updates ficam de fora).</summary>
    public IReadOnlyList<object> Requests => _requests;

    /// <summary>Decide, para cada requisição (exceto a busca de updates), se ela lança em vez de responder.</summary>
    public Func<object, Exception?>? Failure { get; set; }

    /// <summary>Falhas que as próximas buscas de updates lançam, uma por busca, antes de voltarem a entregar os updates.</summary>
    public Queue<Exception> UpdatesFailures { get; } = new();

    public static (ITelegramBotClient Client, FakeTelegramBot Fake) Create(params Update[] updates)
    {
        var client = Create<ITelegramBotClient, FakeTelegramBot>();
        var fake = (FakeTelegramBot)(object)client;
        fake._batches.Enqueue(updates);
        return (client, fake);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod is not { Name: "SendRequest" } || args is not [{ } request, ..])
            throw new NotSupportedException($"O cliente falso não implementa {targetMethod?.Name}");

        // SendRequest<TResponse> devolve Task<TResponse>: o tipo da resposta é o argumento genérico da tarefa.
        var responseType = targetMethod.ReturnType.GetGenericArguments()[0];
        if (request is GetUpdatesRequest)
        {
            if (UpdatesFailures.TryDequeue(out var updatesFailure))
                return Complete(responseType, response: null, updatesFailure);

            if (_batches.Count == 0)
                Shutdown.Cancel();

            return Complete(responseType, _batches.Count > 0 ? _batches.Dequeue() : Array.Empty<Update>(), failure: null);
        }

        _requests.Add(request);
        object? response = responseType == typeof(bool) ? true : responseType == typeof(Message) ? new Message { Id = 1, Chat = new Chat { Id = 1 } } : null;
        return Complete(responseType, response, Failure?.Invoke(request));
    }

    /// <summary>Uma <c>Task&lt;responseType&gt;</c> já concluída com a resposta, ou com a falha, se houver.</summary>
    private static object Complete(Type responseType, object? response, Exception? failure) =>
        typeof(FakeTelegramBot).GetMethod(nameof(CompleteOf), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(responseType).Invoke(null, [response, failure])!;

    private static Task<T> CompleteOf<T>(object? response, Exception? failure) =>
        failure is null ? Task.FromResult((T)response!) : Task.FromException<T>(failure);
}
