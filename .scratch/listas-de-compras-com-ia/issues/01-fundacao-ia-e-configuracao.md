# 01: Fundação de IA: portas, adapters e configuração opcional

**What to build:** as três portas de IA (`ILeitorDeRecibos`, `ITranscricaoDeAudio`, `IInterpretacaoDeFala`), os adapters MEAI/OpenAI, as implementações "não configurado" e a configuração opcional no `.env`. Ainda não há comportamento novo no bot. Ver `../spec.md`, "Fundação", e o ADR 0002.

**Blocked by:** nenhum

**Status:** needs-triage

- [x] Pacotes `Microsoft.Extensions.AI` e `Microsoft.Extensions.AI.OpenAI` (versões exatas e estáveis); o aviso de experimental do `ISpeechToTextClient` fica suprimido só no adapter
- [x] As portas e o tipo `Intencao` em português, sem JSON nem tipos do MEAI vazando (`LeituraDoRecibo`, `CompraCasada`, `CompraExtra` e `RespostaDaIAInvalidaException` já existem, do ticket 02)
- [x] Adapters com `IChatClient` (JSON Schema) e `ISpeechToTextClient`, num `HttpClient` dedicado com timeout de 60 s (leitor de Recibos e transcrição; o da interpretação de fala vem no ticket 07, junto com o contrato dele)
- [x] `OPENAI_API_KEY`, `LLM_MODELO_VISAO`, `LLM_MODELO_TEXTO` e `LLM_MODELO_TRANSCRICAO` mapeados em `Program.cs`, com padrões dos modelos em `appsettings.json`
- [x] `StartupConfigurationCheck`: sem chave, o Marvim sobe; com chave e um modelo vazio, falha com mensagem clara
- [x] Sem chave, as portas registradas são as "não configurado" (lançam uma exceção específica que o handler vai traduzir nos tickets 04 e 07)
- [x] Uma porta pequena `IIndicadorDeDigitacao` (manda a chat action "digitando…"; no-op nos testes), que o handler chama antes de cada porta de IA
- [x] Fakes das três portas em `MarvimAssistant.Tests`, no estilo do `FakeArquivos`
- [x] Testes de `ConfigurationValidationTests` para chave ausente, chave presente e modelo vazio
- [x] Um teste fora da suite normal por adapter, rodado à mão com chave real (`[FactComIA]`: o xUnit v2 não tem `Explicit`)

## Comments

Concluída: 722 testes passam e 2 ficam pulados (os `[FactComIA]` de API real); 28 testes novos. Decisões e pontos que valem registro:
- **Pacote:** só `Microsoft.Extensions.AI.OpenAI` 10.10.1 (de 25/09/2026), que traz `Microsoft.Extensions.AI.Abstractions` 10.10.1 e o SDK `OpenAI` 2.14.0. O `Microsoft.Extensions.AI` base não é necessário. O ADR 0002 foi corrigido (falava em três pacotes).
- **Peças novas:** `ILeitorDeRecibos`, `ITranscricaoDeAudio`, `IInterpretacaoDeFala` (com `Intencao`, `AcaoDaFala` e `PeriodoDoDia`), `IIndicadorDeDigitacao`, `IANaoConfiguradaException` e `IASemConfiguracao`, `LlmOptions` e `LlmOptionsValidator`, `LeitorDeRecibosMeai`, `TranscricaoDeAudioMeai`, `TelegramIndicadorDeDigitacao` e `AddIA` (`IAServiceCollectionExtensions`). Fakes: `FakeLeitorDeRecibos`, `FakeTranscricaoDeAudio`, `FakeInterpretacaoDeFala` e `FakeIndicadorDeDigitacao` (em `FakesDeIA.cs`).
- **Desvio da spec:** o adapter de `IInterpretacaoDeFala` não está aqui. O contrato dele (JSON da `Intencao`, prompt, validação) é do ticket 07, e um adapter sem contrato seria uma casca vazia. Por ora, com chave, `IInterpretacaoDeFala` não está registrado (ninguém o consome ainda); sem chave, é o `IASemConfiguracao`. O ticket 07 registra o adapter no `AddIA`.
- **Configuração:** `OPENAI_API_KEY`, `LLM_MODELO_VISAO`, `LLM_MODELO_TEXTO` e `LLM_MODELO_TRANSCRICAO` entram em `Llm:*`; os padrões do `appsettings.json` são conservadores (`gpt-4o`, `gpt-4o-mini`, `whisper-1`) e podem ser trocados no `.env` sem recompilar. Sem chave o Marvim sobe, mesmo com os modelos preenchidos; com chave e um modelo vazio, falha citando a variável. A mensagem de falha nunca mostra a chave.
- **Descoberta importante (arquivo de áudio):** o adaptador `ISpeechToTextClient` da OpenAI rotula como `audio.mp3` qualquer áudio que não seja um `FileStream`. Um teste de caracterização prova isso. Como a voz do Telegram é OGG/Opus, `TranscricaoDeAudioMeai` entrega o áudio por um arquivo temporário `.ogg` (apagado ao fim, inclusive em falha); se o pacote um dia corrigir isso, o teste de caracterização falha e o arquivo temporário pode sair.
- **Validação da fiação real do SDK, sem rede:** `AddIA` aceita um `HttpMessageHandler` (só os testes o trocam). `ClienteOpenAITests` confere no cliente real: endereço `/chat/completions` e `/audio/transcriptions`, `Authorization: Bearer`, `response_format` `json_schema` com o nome do contrato, imagem como `data:` base64, multipart com `.ogg` e `language=pt`, e que um erro 500 chega como exceção sem o SDK repetir (as retentativas do SDK estão desligadas; quem repete é a `Retentativa`).
- **Prazo:** 60 s de ponta a ponta (`HttpClient.Timeout` e `NetworkTimeout`), separado dos 45 s do Long Polling.
- **Testes com API real:** `[FactComIA]` (`AdaptersComIARealTests`) só roda com `MARVIM_TESTES_COM_IA=1` e `OPENAI_API_KEY`; só a chave não basta, para a suite nunca gastar API por acidente. Precisam de `MARVIM_TESTE_RECIBO` (foto) e `MARVIM_TESTE_AUDIO` (.ogg). Ainda não foram rodados com a API de verdade: a qualidade da leitura e da transcrição fica para validar à mão.
- **Não tratado:** o `IIndicadorDeDigitacao` está registrado no `Program.cs`, mas o handler ainda não o chama (isso é dos tickets 04 e 07). O `Program.cs` não tem teste de ponta a ponta (precisa de token do Telegram); o `AddIA` tem.
- **Emenda (2026-10-14):** o usuário usa o Gemini. Entraram `LLM_PROVEDOR`, o `GeminiCliente` e os três adapters do Gemini (ver a emenda do ADR 0002); a chave é `LLM_API_KEY` (`OPENAI_API_KEY` ainda vale) e os modelos padrão saíram do `appsettings.json` para `LlmOptions.ComPadroes()`. Antes disso a chave do `.env` não era lida e o áudio respondia "Áudio não configurado".

