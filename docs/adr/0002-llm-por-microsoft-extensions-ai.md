# 0002: LLM e transcrição por Microsoft.Extensions.AI atrás de portas do domínio

Status: proposto (2026-10-13)

## Contexto

A leitura de Recibos (visão), a transcrição de áudio e a interpretação do que foi falado exigem chamadas pagas a APIs de LLM. É a primeira dependência externa do Marvim além do Telegram. A suite xUnit precisa continuar rápida, isolada e sem nenhuma chamada paga, e o provedor (e o modelo) deve poder mudar sem mexer no domínio.

## Decisão

O domínio conversa com três portas pequenas, nomeadas pelo que fazem, como `IArquivosDoTelegram` e `IEnvioDeLembrete`:

- `ILeitorDeRecibos`: imagem + Itens pendentes → `LeituraDoRecibo`.
- `ITranscricaoDeAudio`: áudio → texto.
- `IInterpretacaoDeFala`: transcrição (e a anterior, numa correção) + agora em Lisboa → `Intencao`.

As portas devolvem tipos do domínio, nunca JSON. Os adapters usam **Microsoft.Extensions.AI**: `IChatClient` com saída estruturada (`GetResponseAsync<T>`, JSON Schema) para a visão e a interpretação, e `ISpeechToTextClient` para a transcrição. O provedor inicial é a **OpenAI**, com uma chave só para as três coisas. O parsing e a validação da resposta ficam em classes estáticas puras, testadas com JSONs de exemplo. Os modelos são configuração (`LLM_MODELO_VISAO`, `LLM_MODELO_TEXTO`, `LLM_MODELO_TRANSCRICAO`), nunca constantes no código.

O `HttpClient` dos adapters é dedicado, com timeout de 60 s, separado do Long Polling. Falhas passageiras usam a `Retentativa` que o projeto já tem (3 tentativas), sem Polly.

As features são opcionais: sem `OPENAI_API_KEY`, o Marvim sobe normalmente e só os comandos de IA respondem que não estão configurados.

## Alternativas consideradas

- **SDK de um provedor direto no handler:** mais simples no primeiro dia, mas amarra o domínio ao provedor e obriga os testes a simular HTTP.
- **Interfaces genéricas (`ILlmVisionService`, `IAudioTranscriber`):** nomeiam a tecnologia em vez do que o domínio precisa e acabam vazando prompt e JSON para o handler.
- **Provedores diferentes para visão e áudio:** possível depois, trocando só o adapter; para começar, duas chaves seriam só configuração a mais.

## Consequências

- Três pacotes novos (`Microsoft.Extensions.AI`, `Microsoft.Extensions.AI.OpenAI` e o SDK da OpenAI) e um custo por uso.
- O `ISpeechToTextClient` ainda é marcado como experimental no MEAI: o aviso de compilação fica suprimido só no adapter, e a API pode mudar numa atualização.
- Os testes do handler usam fakes das portas. Os adapters reais ficam fora da suite automática (no máximo um teste `Explicit` rodado à mão).
- Recibos e áudios saem do computador para a OpenAI. É aceitável para um assistente pessoal, mas é uma mudança de privacidade em relação a "tudo fica no Vault".
