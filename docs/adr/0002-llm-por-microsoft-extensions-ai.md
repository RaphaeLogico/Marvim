# 0002: LLM e transcrição por Microsoft.Extensions.AI atrás de portas do domínio

Status: aceito (2026-10-14)

## Contexto

A leitura de Recibos (visão), a transcrição de áudio e a interpretação do que foi falado exigem chamadas pagas a APIs de LLM. É a primeira dependência externa do Marvim além do Telegram. A suite xUnit precisa continuar rápida, isolada e sem nenhuma chamada paga, e o provedor (e o modelo) deve poder mudar sem mexer no domínio.

## Decisão

O domínio conversa com três portas pequenas, nomeadas pelo que fazem, como `IArquivosDoTelegram` e `IEnvioDeLembrete`:

- `ILeitorDeRecibos`: imagem + Itens pendentes → `LeituraDoRecibo`.
- `ITranscricaoDeAudio`: áudio → texto.
- `IInterpretacaoDeFala`: transcrição (e a anterior, numa correção) + agora em Lisboa → `Intencao`.

As portas devolvem tipos do domínio, nunca JSON. Os adapters usam **Microsoft.Extensions.AI**: `IChatClient` com saída estruturada (`GetResponseAsync<T>`, JSON Schema) para a visão e a interpretação, e `ISpeechToTextClient` para a transcrição. O provedor inicial é a **OpenAI**, com uma chave só para as três coisas. O parsing e a validação da resposta ficam em classes estáticas puras, testadas com JSONs de exemplo. Os modelos são configuração (`LLM_MODELO_VISAO`, `LLM_MODELO_TEXTO`, `LLM_MODELO_TRANSCRICAO`), nunca constantes no código.

O `HttpClient` dos adapters é dedicado, com timeout de 60 s, separado do Long Polling. Falhas passageiras usam a `Retentativa` que o projeto já tem (3 tentativas), sem Polly.

As features são opcionais: sem `LLM_API_KEY` (ou `OPENAI_API_KEY`), o Marvim sobe normalmente e só os comandos de IA respondem que não estão configurados.

## Alternativas consideradas

- **SDK de um provedor direto no handler:** mais simples no primeiro dia, mas amarra o domínio ao provedor e obriga os testes a simular HTTP.
- **Interfaces genéricas (`ILlmVisionService`, `IAudioTranscriber`):** nomeiam a tecnologia em vez do que o domínio precisa e acabam vazando prompt e JSON para o handler.
- **Provedores diferentes para visão e áudio:** possível depois, trocando só o adapter; para começar, duas chaves seriam só configuração a mais.

## Consequências

- Um pacote novo, `Microsoft.Extensions.AI.OpenAI` 10.10.1 (traz a `Microsoft.Extensions.AI.Abstractions` e o SDK `OpenAI` 2.14.0), e um custo por uso.
- O `ISpeechToTextClient` ainda é marcado como experimental no MEAI: o aviso de compilação fica suprimido só no adapter, e a API pode mudar numa atualização.
- Os testes do handler usam fakes das portas. Os adapters são testados contra clientes MEAI falsos e, no nível do SDK, contra um servidor HTTP falso (`ClienteOpenAITests`), que confere o que sai pela rede sem usar a rede. Só a qualidade da leitura e da transcrição precisa da API de verdade, em testes `[FactComIA]` que ficam pulados a não ser com `MARVIM_TESTES_COM_IA=1` (o xUnit v2 não tem `Explicit`).
- O adaptador de transcrição da OpenAI rotula como `audio.mp3` qualquer áudio que não venha num `FileStream` (há um teste de caracterização disso). Como a mensagem de voz do Telegram é OGG/Opus, o `TranscricaoDeAudioMeai` entrega o áudio por um arquivo temporário `.ogg`, apagado ao fim.
- As retentativas do SDK da OpenAI ficam desligadas: quem repete é a `Retentativa` do Marvim, para o prazo total ser previsível.
- Recibos e áudios saem do computador para a OpenAI. É aceitável para um assistente pessoal, mas é uma mudança de privacidade em relação a "tudo fica no Vault".

## Emenda (2026-10-14): o provedor é o Gemini

O usuário tem um plano do Gemini, não da OpenAI. Os adapters da OpenAI continuam, atrás das mesmas portas, e o provedor se escolhe por `LLM_PROVEDOR` (`gemini`, o padrão, ou `openai`). O Gemini usa **um modelo só** (`gemini-3.8-flash`) para as três tarefas, porque ele entende imagem, áudio e texto pela mesma chamada `generateContent`; não há API de transcrição à parte.

Os adapters do Gemini **não usam o Microsoft.Extensions.AI**: falam HTTP direto com um cliente mínimo (`GeminiCliente`, a chave no cabeçalho `x-goog-api-key`). O MEAI não tem um cliente oficial do Gemini, e o adaptador de áudio dele não cobriria OGG/Opus. Isso não muda as portas, os contratos nem os testes do handler. A saída estruturada usa `responseJsonSchema` com os mesmos schemas dos contratos; os contratos continuam validando a resposta de qualquer jeito. Os padrões dos modelos moram em `LlmOptions.ComPadroes()`, por provedor, e não mais no `appsettings.json`. A chave é `LLM_API_KEY`; `OPENAI_API_KEY` ainda vale, e sem `LLM_PROVEDOR` escolhe a OpenAI.

A validação com a API do Gemini de verdade ainda não foi feita: os adapters foram testados contra um servidor HTTP falso (`ClienteGeminiTests`). Recibos e áudios saem do computador para o Google.

O primeiro padrão (`gemini-2.5-flash`) já não era oferecido a contas novas e o Gemini respondeu 404; o padrão passou a `gemini-3.8-flash`, o que o próprio erro do Google indicou. Modelos do Gemini saem de linha com frequência: se acontecer de novo, a saída imediata é `LLM_MODELO_*` no `.env`, sem recompilar.
