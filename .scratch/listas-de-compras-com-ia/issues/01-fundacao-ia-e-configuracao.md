# 01: Fundação de IA: portas, adapters e configuração opcional

**What to build:** as três portas de IA (`ILeitorDeRecibos`, `ITranscricaoDeAudio`, `IInterpretacaoDeFala`), os adapters MEAI/OpenAI, as implementações "não configurado" e a configuração opcional no `.env`. Ainda não há comportamento novo no bot. Ver `../spec.md`, "Fundação", e o ADR 0002.

**Blocked by:** nenhum

**Status:** needs-triage

- [ ] Pacotes `Microsoft.Extensions.AI` e `Microsoft.Extensions.AI.OpenAI` (versões exatas e estáveis); o aviso de experimental do `ISpeechToTextClient` fica suprimido só no adapter
- [ ] As portas e o tipo `Intencao` em português, sem JSON nem tipos do MEAI vazando (`LeituraDoRecibo`, `CompraCasada`, `CompraExtra` e `RespostaDaIAInvalidaException` já existem, do ticket 02)
- [ ] Adapters com `IChatClient` (`GetResponseAsync<T>`, JSON Schema) e `ISpeechToTextClient`, num `HttpClient` dedicado com timeout de 60 s
- [ ] `OPENAI_API_KEY`, `LLM_MODELO_VISAO`, `LLM_MODELO_TEXTO` e `LLM_MODELO_TRANSCRICAO` mapeados em `Program.cs`, com padrões dos modelos em `appsettings.json`
- [ ] `StartupConfigurationCheck`: sem chave, o Marvim sobe; com chave e um modelo vazio, falha com mensagem clara
- [ ] Sem chave, as portas registradas são as "não configurado" (lançam uma exceção específica que o handler vai traduzir nos tickets 04 e 07)
- [ ] Uma porta pequena `IIndicadorDeDigitacao` (manda a chat action "digitando…"; no-op nos testes), que o handler chama antes de cada porta de IA
- [ ] Fakes das três portas em `MarvimAssistant.Tests`, no estilo do `FakeArquivos`
- [ ] Testes de `ConfigurationValidationTests` para chave ausente, chave presente e modelo vazio
- [ ] Um teste `Explicit` (fora da suite normal) por adapter, rodado à mão com chave real

## Comments
