# 03: Disparo dos Lembretes vencidos

**What to build:** O módulo `DisparoDeLembretes.ExecutarAsync(ct)` envia os Lembretes `pendente` vencidos e grava `enviado`. Um `BackgroundService` fino roda o tick na partida e depois a cada 30 s. Os atrasados por downtime saem com o horário original indicado. Ainda sem retentativa: uma falha no envio deixa o Lembrete `pendente` para o próximo tick. Ver `../spec.md`, "Disparo", "Mensagem disparada" e "Garantia de entrega".

**Blocked by:** 02

**Status:** ready-for-agent

- [ ] Porta `IEnvioDeLembrete`, com a implementação real sobre o `ITelegramBotClient`: envia ao `AllowedUserId`, como resposta ao `telegram_message_id`, com `allow_sending_without_reply`
- [ ] O tick lê `Lembretes/` a cada execução e envia, em ordem de `remind_at`, os Lembretes `pendente` com `remind_at` ≤ agora
- [ ] A mensagem é "⏰ <texto>", com " · era para <ddd dd/MM> às <HH:mm>" quando o envio passa de 1 minuto depois do `remind_at`
- [ ] `status: enviado` é gravado só depois do envio bem-sucedido (pelo menos uma vez), pela mesma transição atômica e serializada do `LembreteStore`
- [ ] Edições manuais valem: um `remind_at` alterado à mão é respeitado, e um `status` diferente de `pendente` não dispara
- [ ] Um arquivo com frontmatter ilegível é ignorado com aviso no log, e os outros seguem
- [ ] Uma exceção num Lembrete não impede os outros do mesmo tick
- [ ] `BackgroundService` com `PeriodicTimer(30 s, timeProvider)` e tick imediato na partida, sem lógica própria
- [ ] Testes do tick com `FakeTimeProvider`, Vault temporário e envio falso: no horário, antes do horário, atrasado (com sufixo), ordem, já enviado/cancelado/aguardando ignorados, edição manual, frontmatter inválido e exceção isolada
