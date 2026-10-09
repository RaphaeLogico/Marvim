# 03: Disparo dos Lembretes vencidos

**What to build:** O módulo `DisparoDeLembretes.ExecutarAsync(ct)` envia os Lembretes `pendente` vencidos e grava `enviado`. Um `BackgroundService` fino roda o tick na partida e depois a cada 30 s. Os atrasados por downtime saem com o horário original indicado. Ainda sem retentativa: uma falha no envio deixa o Lembrete `pendente` para o próximo tick. Ver `../spec.md`, "Disparo", "Mensagem disparada" e "Garantia de entrega".

**Blocked by:** 02

**Status:** ready-for-agent

- [x] Porta `IEnvioDeLembrete`, com a implementação real sobre o `ITelegramBotClient`: envia ao `AllowedUserId`, como resposta ao `telegram_message_id`, com `allow_sending_without_reply`
- [x] O tick lê `Lembretes/` a cada execução e envia, em ordem de `remind_at`, os Lembretes `pendente` com `remind_at` ≤ agora
- [x] A mensagem é "⏰ <texto>", com " · era para <ddd dd/MM> às <HH:mm>" quando o envio passa de 1 minuto depois do `remind_at`
- [x] `status: enviado` é gravado só depois do envio bem-sucedido (pelo menos uma vez), pela mesma transição atômica e serializada do `LembreteStore`
- [x] Edições manuais valem: um `remind_at` alterado à mão é respeitado, e um `status` diferente de `pendente` não dispara
- [x] Um arquivo com frontmatter ilegível é ignorado com aviso no log, e os outros seguem
- [x] Uma exceção num Lembrete não impede os outros do mesmo tick
- [x] `BackgroundService` com `PeriodicTimer(30 s, timeProvider)` e tick imediato na partida, sem lógica própria
- [x] Testes do tick com `FakeTimeProvider`, Vault temporário e envio falso: no horário, antes do horário, atrasado (com sufixo), ordem, já enviado/cancelado/aguardando ignorados, edição manual, frontmatter inválido e exceção isolada

## Comments

Concluída: 212 testes passam (31 novos, todos no tick; os casos de `FusoLisboa.TryParse` passam por ele). Decisões e pontos que a revisão levantou:
- **Desligamento não é o mesmo que timeout:** o `HttpClient` lança `TaskCanceledException` (uma `OperationCanceledException`) quando o Telegram estoura o tempo. O filtro `ex is not OperationCanceledException` deixava isso derrubar o ciclo (e o worker). O que distingue o desligamento é o próprio token: `catch ... when (!ct.IsCancellationRequested)`, no tick e no worker. O `TelegramPollingWorker` (da captura de notas) ainda usa o filtro antigo no `foreach` dos updates; não mexi nele.
- **Relê antes de enviar:** `ListDueAsync` tira uma foto, e um Lembrete na fila pode ter sido cancelado ou adiado no Obsidian. `ReloadDueAsync` relê o arquivo sob o lock logo antes do envio e descarta quem já não é pendente ou vencido. Fica uma janela mínima entre essa leitura e o envio, coberta só pelo `MarkSentAsync` (que não sobrescreve um arquivo que deixou de ser pendente). O ticket 05 trata o Cancelar do Telegram contra o tick.
- **Gravar `enviado` não é cancelável:** depois que o aviso saiu, o `MarkSentAsync` roda com `CancellationToken.None`; senão um desligamento no meio repetiria o aviso. Se a gravação falhar (arquivo preso pelo Obsidian), o log diz que ele foi enviado e será enviado de novo, o ciclo continua e o aviso chega duplicado, nunca perdido.
- **Atraso medido no envio:** o "era para …" usa a hora de cada envio, e não a do início do ciclo.
- **Primeiro ciclo fora da thread de partida:** `await Task.Yield()` no início do `LembretesWorker`, para a leitura de arquivos não atrasar os outros serviços do host.
- **`remind_at` sem offset é hora de Lisboa:** como o Obsidian grava uma propriedade de data e hora (`2026-10-08T14:00`). Com offset (`+01:00`, `Z`, `-03`) vale o offset. Uma data sem hora vira meia-noite de Lisboa, e um horário que cai na hora que não existe ou se repete na mudança de horário de verão usa o offset padrão; nenhum dos dois tem teste.
- **Interface do envio:** `IEnvioDeLembrete.EnviarAsync` lança em caso de falha. O ticket 04 troca isso por um resultado (`Enviado`, `FalhaTransitoria`, `FalhaPermanente`).
- **Não tratado:** um arquivo inválido gera um aviso no log a cada ciclo (30 s). O `Texto` do Lembrete vem do corpo do arquivo com `Trim()`, então espaços e linhas em branco nas pontas não vão no aviso.
- **Validar à mão no Telegram:** o envio real (`TelegramEnvioDeLembrete`, com `AllowSendingWithoutReply`) e o `PeriodicTimer` do worker não têm teste automatizado, conforme a spec. Conferir: o aviso chega como resposta ao `/lembrete`; um Lembrete vencido com o bot desligado chega na partida com "era para …".
