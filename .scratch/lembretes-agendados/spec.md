# Spec: Lembretes Agendados

Status: ready-for-agent

## Problem Statement

Muitas coisas que mando ao Marvim não são para guardar, e sim para lembrar numa hora certa ("ligar pro banco", "tirar a roupa da máquina"). Hoje elas viram uma Nota na Inbox e dependem de eu abrir o Obsidian no momento certo, o que quase nunca acontece. Quero mandar o lembrete pelo Telegram (no celular ou no computador), escolher a hora com um toque e receber o aviso do próprio bot quando a hora chegar, mesmo que o bot tenha ficado desligado nesse meio tempo.

## Solution

Um comando novo, `/lembrete <texto>`. O bot grava um **Lembrete** como nota na pasta `Lembretes/` do Vault e responde com botões de horário rápido: `+15m`, `+30m`, `+1h`, `Hoje 20:00` e `Amanhã 09:00`. Ao tocar num deles, a mensagem dos botões vira a confirmação com a data e a hora exatas e um botão `Cancelar`. Um disparo em segundo plano confere a cada 30 segundos os Lembretes vencidos e envia "⏰ <texto>" no chat privado, como resposta à mensagem original. Os Lembretes que venceram com o bot desligado são enviados assim que ele volta, com o horário original indicado. Uma falha passageira do Telegram não perde o Lembrete: ele é reenviado com espera crescente até conseguir.

O Mini App com seletor visual de data e hora fica para uma etapa seguinte (ticket 07).

## User Stories

1. Como usuário, quero mandar `/lembrete Ligar pro banco` e receber botões de horário, para que eu agende um lembrete em segundos.
2. Como usuário, quero os atalhos `+15m`, `+30m` e `+1h`, contados a partir do momento em que toco no botão, para que os lembretes curtos sejam um toque só.
3. Como usuário, quero os atalhos `Hoje 20:00` e `Amanhã 09:00` no fuso de Lisboa, para que os horários batam com o meu relógio.
4. Como usuário, quero que o botão `Hoje 20:00` não apareça se já passou das 20:00, para que eu não agende algo no passado.
5. Como usuário, quero que a mensagem dos botões vire "⏰ Lembrete agendado para sex 10/10 às 09:00", para que eu tenha certeza do horário calculado.
6. Como usuário, quero um botão `Cancelar` na confirmação, para que eu desfaça um lembrete agendado por engano.
7. Como usuário, quero receber "⏰ Ligar pro banco" como resposta à minha mensagem original quando chegar a hora, para que eu tenha o contexto do que pedi.
8. Como usuário, quero que os lembretes vencidos com o bot desligado sejam enviados quando ele voltar, com "· era para qui 09/10 às 14:00", para que nenhum lembrete se perca e eu saiba que atrasou.
9. Como usuário, quero que uma falha passageira do Telegram faça o bot tentar de novo sozinho, para que uma queda de rede não me faça perder o lembrete.
10. Como usuário, quero que um erro permanente (por exemplo, bot bloqueado) marque o lembrete como falho e fique no log, para que o bot não tente para sempre algo impossível.
11. Como usuário, quero ver e editar meus lembretes como notas no Obsidian, para que eu possa mudar o horário ou cancelar sem o Telegram.
12. Como usuário, quero que o bot respeite as mudanças que eu fizer à mão em `remind_at` e `status`, para que o Vault seja a fonte da verdade.
13. Como usuário, quero que um lembrete com frontmatter inválido seja ignorado com aviso no log, sem travar os outros.
14. Como usuário, quero que lembretes enviados e cancelados fiquem no Vault com o status atualizado, para que eu tenha um histórico e decida quando apagar.
15. Como usuário, quero que `/lembrete` sem texto responda "Use /lembrete <texto>", para que eu saiba como usar o comando.
16. Como usuário, quero que um `/lembrete` reprocessado depois de uma queda não crie um segundo lembrete.
17. Como usuário, quero que tocar de novo num botão velho responda "Esse Lembrete já foi agendado" (ou "já foi enviado"), sem mudar nada.
18. Como usuário, quero que o `/start` mencione o `/lembrete` e que o comando apareça no menu "/" do Telegram, no celular e no Desktop.
19. Como usuário, quero usar o bot também pelo Telegram Desktop, para que eu agende lembretes do computador.

## Implementation Decisions

- **Lembrete não é Nota:** é um conceito próprio (ver `GLOSSARY.md`). Não vai para a Inbox, não tem Categorias e não cria Hub. Hashtags no texto ficam só como texto.
- **Persistência:** uma nota por Lembrete em `Lembretes/` na raiz do Vault (pasta criada na primeira gravação). Ver `docs/adr/0001-lembretes-persistidos-no-vault.md`.
- **Nome do arquivo:** mesmo padrão da Nota, `yyyy-MM-dd HHmm - <três primeiras palavras>.md`, usando a data de **criação** (data da mensagem do `/lembrete`, em Lisboa). O nome nunca muda; colisões recebem ` (2)`, ` (3)`… como no `InboxStore`. Título e sanitização reaproveitam as regras do `NotaComposer`.
- **Formato:** frontmatter seguido de uma linha em branco e do texto do lembrete (o que vem depois de `/lembrete `), em UTF-8 sem BOM:
  ```yaml
  ---
  created: 2026-10-09T14:32:05+01:00
  source: telegram
  telegram_message_id: 1234
  status: pendente
  remind_at: 2026-10-10T09:00:00+01:00
  tentativas: 0
  proxima_tentativa:
  ---

  Ligar pro banco
  ```
  `remind_at` e `proxima_tentativa` ficam vazios quando não se aplicam. Datas em ISO 8601 com o offset de Lisboa.
- **Estados:** `aguardando_horario` (gravado no `/lembrete`, antes da escolha) → `pendente` → `enviado`; e também `cancelado` e `falhou`. Um `aguardando_horario` esquecido nunca dispara.
- **Por que gravar já no `/lembrete`:** o `callback_data` do Telegram tem no máximo 64 bytes, e o texto não cabe. Os botões levam só o identificador do Lembrete (o `telegram_message_id` da mensagem `/lembrete`) e a escolha, por exemplo `lem:1234:+15m`.
- **Vault como fonte da verdade:** cada tick relê os arquivos de `Lembretes/`. Mudanças feitas à mão em `remind_at` ou `status` valem. Um arquivo com frontmatter ilegível (data inválida, status desconhecido) é ignorado com aviso no log.
- **Gravação atômica:** cada mudança de status grava um arquivo temporário e troca com `File.Replace`, para nunca deixar um Lembrete pela metade.
- **Concorrência:** um único `LembreteStore` compartilhado (singleton), com um `SemaphoreSlim` que serializa as transições. Toda transição confere o status atual antes de gravar.
- **Horários:**
  - `+15m`, `+30m` e `+1h` contam a partir do processamento do clique (o `CallbackQuery` não traz data);
  - `Hoje 20:00` e `Amanhã 09:00` usam o fuso `Europe/Lisbon`;
  - `Hoje 20:00` só aparece se, no momento de montar o teclado, a hora local for anterior às 20:00. Se for clicado depois das 20:00 (teclado velho), responde com um toast "Esse horário já passou" e mantém os botões.
- **Confirmação:** o bot edita a mensagem dos botões para "⏰ Lembrete agendado para <ddd dd/MM> às <HH:mm>", com apenas o botão `Cancelar`, e responde ao callback.
- **Cliques velhos e duplos:** são respondidos só com toast (`answerCallbackQuery`) e não mudam o Vault:
  - horário escolhido para um Lembrete que já não está `aguardando_horario`: "Esse Lembrete já foi agendado";
  - `Cancelar` num Lembrete `enviado`: "Esse Lembrete já foi enviado";
  - `Cancelar` num Lembrete já `cancelado`: "Esse Lembrete já foi cancelado";
  - Lembrete não encontrado (arquivo apagado ou movido): "Esse Lembrete não existe mais".
- **Cancelar:** vale para `aguardando_horario` e `pendente`. A mensagem é editada para "❌ Lembrete cancelado". O bot nunca apaga arquivos.
- **Entrada inválida e duplicata:**
  - `/lembrete` sem texto (ou `/lembrete@bot` sem texto) responde "Use /lembrete <texto>" e não cria nada;
  - um `/lembrete` reprocessado (mesmo `telegram_message_id` já em `Lembretes/`) não cria outro arquivo. O bot reenvia o teclado de horários se o Lembrete ainda está `aguardando_horario`, ou a confirmação se já foi agendado.
- **Disparo (módulo central):** `DisparoDeLembretes.ExecutarAsync(ct)` é um tick. Ele lê os Lembretes `pendente` cujo `remind_at` já passou e cuja `proxima_tentativa` está vazia ou já passou, em ordem de `remind_at`, e envia um por vez. Esse método não tem timer.
- **Disparo (adaptador fino):** um `BackgroundService` com `new PeriodicTimer(TimeSpan.FromSeconds(30), timeProvider)`, que roda um tick imediato na partida e depois um a cada 30 s. Nenhuma lógica fica fora do tick.
- **Mensagem disparada:** "⏰ <texto>", enviada ao `AllowedUserId` (o chat privado tem o mesmo id do usuário) como resposta ao `telegram_message_id`, com `allow_sending_without_reply`. Se o envio acontece mais de 1 minuto depois de `remind_at`, acrescenta " · era para <ddd dd/MM> às <HH:mm>". Sem botão de soneca.
- **Garantia de entrega:** pelo menos uma vez. O bot envia e só depois grava `status: enviado`. Uma queda entre os dois passos gera um Lembrete duplicado, nunca um perdido.
- **Falhas no envio:**
  - **transitórias** (rede, timeout, HTTP 5xx, 429): o Lembrete continua `pendente`, `tentativas` aumenta e `proxima_tentativa` = agora + backoff exponencial de 1m, 2m, 4m… com teto de 30m. No 429, usa o `retry_after` do Telegram se for maior. O bot nunca desiste;
  - **permanentes** (403 e 400, como bot bloqueado ou chat não encontrado): `status: falhou` e registro de erro no log;
  - um erro inesperado com um Lembrete não impede o envio dos outros no mesmo tick.
- **Seam do handler:** `HandleAsync` deixa de devolver `string?` e passa a devolver uma `Resposta` que descreve o que o adaptador deve fazer: enviar texto (com teclado inline opcional, como resposta à mensagem), editar uma mensagem (texto e teclado) ou responder a um callback (toast), ou nada. O worker só traduz a `Resposta` em chamadas ao `ITelegramBotClient`.
- **Worker:** `AllowedUpdates` passa a incluir `CallbackQuery`. Callbacks de outros usuários são ignorados (com log) como as mensagens.
- **Relógio:** um `TimeProvider` é injetado (o `TimeProvider.System` em produção) no handler, no disparo e no `NotaComposer`, que hoje usa só a data da mensagem. Fuso fixo `Europe/Lisbon`.
- **Porta de envio:** `IEnvioDeLembrete`, implementada sobre o `ITelegramBotClient`. Ela traduz as exceções do Telegram em resultado `Enviado`, `FalhaTransitoria(retryAfter?)` ou `FalhaPermanente`, para que o disparo não conheça a biblioteca.
- **Descoberta:** o `/start` responde "Marvim pronto. Mande um texto para criar uma nota ou use /lembrete <texto> para agendar um lembrete". Na partida, o bot chama `SetMyCommands` com `/lembrete`. Se falhar, só registra um aviso no log.
- **Sem listagem:** não há `/lembretes` nem outro comando de listagem na v1. Qualquer outro comando continua sendo "Comando desconhecido".

## Testing Decisions

- **O que é um bom teste aqui:** como nas specs anteriores, só comportamento externo. Para o handler: dado um `Update`, qual `Resposta` volta e quais arquivos aparecem em `Lembretes/`, com qual conteúdo. Para o disparo: dado o Vault e o relógio, o que o envio falso recebeu e como os arquivos ficaram.
- **Relógio falso:** `FakeTimeProvider` (pacote `Microsoft.Extensions.TimeProvider.Testing`), com o horário ajustado por teste. Nenhum teste espera tempo real.
- **Vault real temporário**, criado e apagado por teste, como nos testes existentes. Sem mock do sistema de arquivos.
- **Envio falso:** uma implementação de `IEnvioDeLembrete` nos testes que grava as chamadas e pode responder `FalhaTransitoria`, `FalhaPermanente` ou lançar exceção de propósito.
- **Cobertura esperada:**
  - teclado: com e sem `Hoje 20:00`;
  - os cinco atalhos, inclusive a virada de horário de verão (`Amanhã 09:00` no dia da mudança);
  - frontmatter exato em cada estado;
  - confirmação, cliques velhos e `Cancelar` em cada estado;
  - `/lembrete` sem texto e `/lembrete` duplicado;
  - edição manual de `remind_at` e `status` respeitada;
  - frontmatter inválido ignorado;
  - disparo no horário e atrasado (com o sufixo "era para");
  - ordem de envio;
  - backoff 1m → 2m → 4m → teto de 30m, e `retry_after` do 429;
  - falha permanente virando `falhou`;
  - um Lembrete com erro sem bloquear os outros.
- **Concorrência:** um teste que roda o tick e um `Cancelar` ao mesmo tempo sobre o mesmo Lembrete e confere que o arquivo termina num estado válido.
- **Fora dos testes automatizados:** o `PeriodicTimer` no `BackgroundService`, a tradução de `Resposta` em chamadas do Telegram no worker, a implementação real de `IEnvioDeLembrete` e o `SetMyCommands`. São validados manualmente contra o Telegram real, no celular e no Desktop.
- **Prior art:** `TelegramUpdateHandlerTests` (Vault temporário, `Update`s montados à mão) e os testes de retentativa do `InboxStore`.

## Out of Scope

- Mini App com seletor de data e hora (ticket 07, `needs-triage`).
- Horário digitado em texto livre ("amanhã 15:30").
- Soneca (repetir +15m depois do disparo).
- Lembretes recorrentes.
- Comando de listagem pelo Telegram.
- Categorias, Hubs e Hashtags em Lembretes.
- Limpeza automática de Lembretes `aguardando_horario` esquecidos ou de Lembretes antigos.
- Vários usuários e chats que não sejam privados.

## Further Notes

- O bot roda localmente e é iniciado à mão, então o downtime é o caso normal. O envio dos atrasados na partida é parte central da feature, não um caso de borda.
- Vocabulário conforme `GLOSSARY.md`: **Vault**, **Nota**, **Lembrete**.
- Decisão registrada em `docs/adr/0001-lembretes-persistidos-no-vault.md`.
- Mini App: o `sendData` só funciona para Mini App aberto por botão de *reply keyboard*. Um botão `web_app` num teclado inline exigiria `answerWebAppQuery` chamado por um backend HTTPS, que o Marvim não tem. O Telegram Desktop e o Web aceitam Mini Apps, então o caminho do ticket 07 vale também no computador.
