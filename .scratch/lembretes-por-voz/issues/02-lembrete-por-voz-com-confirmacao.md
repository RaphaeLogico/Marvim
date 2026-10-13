# 02: Lembrete por voz com Confirmação

**What to build:** quando a interpretação de um áudio é `lembrete`, a prévia mostra o texto e o horário resolvido. O Confirmar cria o Lembrete já `pendente`, com a mensagem de agendado e o botão Cancelar. Sem horário, a prévia vem sem Confirmar e pede uma correção por reply. Ver `../spec.md`, de "Prévia com horário" a "Sem Mini App".

**Blocked by:** 01; `../../listas-de-compras-com-ia/issues/07-voz-transcricao-confirmacao-e-nota.md`

**Status:** needs-triage

- [ ] A interpretação de fala passa a devolver `texto`, `quando` e `periodo` para `acao: lembrete` (schema e validação pura atualizados, com testes de JSON); o prompt leva "agora em Lisboa" com o dia da semana
- [ ] `acao: lembrete` deixa de cair em Nota (regra provisória do ticket 07 do épico de compras)
- [ ] Prévia com horário: `→ ⏰ <texto> · ter 14/10 09:00` + Confirmar/Descartar
- [ ] Prévia sem horário: o motivo, o pedido de dia e hora, e só o Descartar; a Confirmação fica guardada para a correção ter contexto
- [ ] Correção por reply (voz ou texto) refaz a interpretação com a fala anterior e pode trocar o horário ou o texto
- [ ] Confirmar: `CreateOrGetAsync` + `ScheduleAsync` com o id e a data da mensagem que originou a Confirmação; edita a prévia para `LembreteMensagens.Agendado` + `CancelarButton`; o Lembrete nunca fica `aguardando_horario`
- [ ] Horário passado entre a prévia e o toque: toast "Esse horário já passou" e prévia refeita sem Confirmar
- [ ] Falha do Vault: toast "❌ Erro ao salvar lembrete"; a Confirmação continua
- [ ] Sem Mini App e sem teclado de horários neste fluxo
- [ ] Testes do handler: arquivo exato em `Lembretes/` (`status: pendente`, `remind_at`), com e sem horário, correção, Descartar, horário vencido no toque, falha do Vault; o disparo de um Lembrete criado por voz igual aos outros

## Comments
