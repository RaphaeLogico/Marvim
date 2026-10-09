# 01: Resposta, callbacks e relógio injetável

**What to build:** Preparar a seam do handler para os Lembretes, sem mudar o comportamento atual. `HandleAsync` passa a devolver uma `Resposta` em vez de `string?`. O worker também passa a receber `CallbackQuery` e traduz a `Resposta` em chamadas ao Telegram. Um `TimeProvider` é injetado no handler e no `NotaComposer`. Ver `../spec.md`, "Seam do handler", "Worker" e "Relógio".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [ ] `Resposta` cobre: nada; enviar texto como resposta à mensagem, com teclado inline opcional; editar uma mensagem (texto e teclado); e responder a um callback (toast)
- [ ] Todas as respostas atuais (Nota criada, erro, só texto, `/start`, comando desconhecido) viram `Resposta` de envio de texto, e os testes existentes são adaptados sem mudar o texto esperado
- [ ] `AllowedUpdates` inclui `CallbackQuery`. Um callback de outro usuário é ignorado e registrado no log, e qualquer callback do usuário autorizado ainda sem tratamento é só respondido (para o Telegram parar o "carregando")
- [ ] O worker traduz cada tipo de `Resposta` em `SendMessage`, `EditMessageText` ou `AnswerCallbackQuery` e continua avançando o offset só depois do processamento
- [ ] `TimeProvider` registrado no DI (`TimeProvider.System`) e recebido pelo handler. Um fuso `Europe/Lisbon` compartilhado substitui o estático do `NotaComposer`
- [ ] Pacote `Microsoft.Extensions.TimeProvider.Testing` no projeto de testes, e os testes do handler constroem com `FakeTimeProvider`
- [ ] Teste: callback de usuário não autorizado ignorado; callback autorizado sem tratamento só recebe resposta
