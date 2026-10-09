# 01: Resposta, callbacks e relógio injetável

**What to build:** Preparar a seam do handler para os Lembretes, sem mudar o comportamento atual. `HandleAsync` passa a devolver uma `Resposta` em vez de `string?`. O worker também passa a receber `CallbackQuery` e traduz a `Resposta` em chamadas ao Telegram. Um `TimeProvider` é injetado no handler e no `NotaComposer`. Ver `../spec.md`, "Seam do handler", "Worker" e "Relógio".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [x] `Resposta` cobre: nada; enviar texto como resposta à mensagem, com teclado inline opcional; editar uma mensagem (texto e teclado); e responder a um callback (toast)
- [x] Todas as respostas atuais (Nota criada, erro, só texto, `/start`, comando desconhecido) viram `Resposta` de envio de texto, e os testes existentes são adaptados sem mudar o texto esperado
- [x] `AllowedUpdates` inclui `CallbackQuery`. Um callback de outro usuário é ignorado e registrado no log, e qualquer callback do usuário autorizado ainda sem tratamento é só respondido (para o Telegram parar o "carregando")
- [x] O worker traduz cada tipo de `Resposta` em `SendMessage`, `EditMessageText` ou `AnswerCallbackQuery` e continua avançando o offset só depois do processamento
- [x] `TimeProvider` registrado no DI (`TimeProvider.System`) e recebido pelo handler. Um fuso `Europe/Lisbon` compartilhado substitui o estático do `NotaComposer`
- [x] Pacote `Microsoft.Extensions.TimeProvider.Testing` no projeto de testes, e os testes do handler constroem com `FakeTimeProvider`
- [x] Teste: callback de usuário não autorizado ignorado; callback autorizado sem tratamento só recebe resposta

## Comments

Concluída: 146 testes passam (3 novos, de callback). Decisões e pontos que a revisão levantou:
- **`Resposta` sem ids:** é um valor puro (`Envio`, `Edicao`, `Callback`, todos opcionais e combináveis, com igualdade por valor). O worker tira o chat e a mensagem do próprio `Update`: o `Envio` responde à mensagem que chegou, a `Edicao` edita a mensagem em que o botão foi tocado. Os testes comparam com `Resposta.Texto("...")` e `Resposta.Nenhuma`.
- **`NotaComposer` sem `TimeProvider`:** a spec pedia o `TimeProvider` também no `NotaComposer`, mas ele só usa a data da mensagem, nunca o relógio, então injetá-lo seria um parâmetro sem uso. Só o fuso foi compartilhado (`FusoLisboa.Zone`). Se um dia ele precisar da hora de agora, o `TimeProvider` entra nesse momento.
- **`TimeProvider` ainda sem uso no handler:** está na seam, como o ticket pede, mas só os Lembretes (ticket 02) vão lê-lo. O campo `_timeProvider` existe para isso.
- **Worker (fora dos testes automatizados, conforme a spec):** o callback é respondido por último, para uma falha dele não impedir a edição. O `Envio` só vale para updates de mensagem. Uma `Edicao` sem mensagem acessível vai para o log como aviso.
- **Callback de outro usuário:** fica sem resposta, então o Telegram mostra o "carregando" por alguns segundos. É proposital, para não revelar que o bot responde.
- **Não testado:** a tradução de `Resposta` em chamadas do Telegram (validar à mão no ticket 02) e o log do callback não autorizado.
- **Binários travados:** durante o desenvolvimento havia um `MarvimAssistant.exe` rodando, então os testes foram executados com `--artifacts-path` num diretório separado.
