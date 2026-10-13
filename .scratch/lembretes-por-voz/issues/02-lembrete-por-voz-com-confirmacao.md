# 02: Lembrete por voz com Confirmação

**What to build:** quando a interpretação de um áudio é `lembrete`, a prévia mostra o texto e o horário resolvido. O Confirmar cria o Lembrete já `pendente`, com a mensagem de agendado e o botão Cancelar. Sem horário, a prévia vem sem Confirmar e pede uma correção por reply. Ver `../spec.md`, de "Prévia com horário" a "Sem Mini App".

**Blocked by:** 01; `../../listas-de-compras-com-ia/issues/07-voz-transcricao-confirmacao-e-nota.md`

**Status:** needs-triage

- [x] A interpretação de fala passa a devolver `texto`, `quando` e `periodo` para `acao: lembrete` (schema e validação pura atualizados, com testes de JSON); o prompt leva "agora em Lisboa" com o dia da semana
- [x] `acao: lembrete` deixa de cair em Nota (regra provisória do ticket 07 do épico de compras)
- [x] Prévia com horário: `→ ⏰ <texto> · ter 14/10 09:00` + Confirmar/Descartar
- [x] Prévia sem horário: o motivo, o pedido de dia e hora, e só o Descartar; a Confirmação fica guardada para a correção ter contexto
- [x] Correção por reply (voz ou texto) refaz a interpretação com a fala anterior e pode trocar o horário ou o texto
- [x] Confirmar: `CreateOrGetAsync` + `ScheduleAsync` com o id e a data da mensagem que originou a Confirmação; edita a prévia para `LembreteMensagens.Agendado` + `CancelarButton`; o Lembrete nunca fica `aguardando_horario`
- [x] Horário passado entre a prévia e o toque: toast "Esse horário já passou" e prévia refeita sem Confirmar
- [x] Falha do Vault: toast "❌ Erro ao salvar lembrete"; a Confirmação continua
- [x] Sem Mini App e sem teclado de horários neste fluxo
- [x] Testes do handler: arquivo exato em `Lembretes/` (`status: pendente`, `remind_at`), com e sem horário, correção, Descartar, horário vencido no toque, falha do Vault; o disparo de um Lembrete criado por voz igual aos outros

## Comments

Concluída: 1122 testes passam e 2 ficam pulados (eram 1089 e 2 antes do ticket); 34 casos novos em `TelegramUpdateHandlerTests.VozLembretes.cs`, menos o teste do ticket 07 que tratava o Lembrete como Nota. Decisões e pontos que valem registro:
- **Resolução uma vez só, na prévia:** `HorarioFalado.Resolver` roda quando a prévia é montada e o resultado fica na `ConfirmacaoDeVoz` (`Horario`). O Confirmar usa esse instante, não resolve de novo: se "às 14:40" passou entre a prévia e o toque, o resultado não vira "amanhã" em silêncio; vira o aviso (testado: o relógio avança 15 min e nada é gravado).
- **Prévia com horário:** `→ ⏰ ligar pro banco · sex 09/10 às 09:00` (o mesmo formato "dia da semana + dd/MM + às HH:mm" do `LembreteMensagens.Quando`, em vez do "09:00" sem "às" que a spec usava como exemplo, para a prévia e a confirmação falarem igual), com Confirmar e Descartar. Cobertos: data + hora, data + período (9h, 15h, 20h), só a hora e só o período (hoje se ainda vem, senão amanhã) e a hora que vale mais que o período.
- **Prévia sem horário:** `→ ⏰ ligar pro banco · <motivo>` com o motivo de `HorarioFalado` ("não identifiquei quando te lembrar", "esse horário já passou", "esse horário não existe por causa da mudança de hora"), a dica "Responda a esta mensagem com outro áudio ou texto dizendo o dia e a hora." e **só o botão Descartar**. A Confirmação é guardada mesmo assim, para o Descartar funcionar e a correção por resposta seguir (a prévia continua sendo reconhecida: a leitura passou a procurar o começo comum das duas dicas). Um toque forjado em `voz:c` numa prévia sem horário só devolve o motivo e não grava nada.
- **Confirmar:** cria o Lembrete (id e data da mensagem de voz), agenda no horário da prévia e edita para "⏰ Lembrete agendado para sex 09/10 às 09:00" com o botão **Cancelar** de sempre (`lem:<id>:cancelar`, testado até o cancelamento). O arquivo é idêntico ao de um Lembrete criado por texto e agendado por botão, e o `ListDueAsync` do disparo o enxerga no horário. Não há teclado de horários nem Mini App em nenhum ponto do fluxo.
- **Idempotência e restos:** o Lembrete é achado pelo id da mensagem. Uma tentativa anterior que criou o arquivo mas falhou ao agendar é reaproveitada (sem arquivo duplicado); se o agendamento já tinha acontecido e a resposta se perdeu, a edição mostra o horário que está no arquivo; um Lembrete já cancelado ou enviado responde "Esse Lembrete já foi agendado". Descartar cancela (melhor esforço) um Lembrete aguardando horário que uma tentativa falha tenha deixado; sem restos, não faz nada.
- **Falha do Vault:** toast "❌ Erro ao salvar lembrete", a Confirmação continua e o segundo toque funciona.
- **Correção:** "amanhã às 10" respondendo a uma prévia sem horário gera uma prévia com Confirmar (a mensagem da correção passa a ser o id do Lembrete); corrigir de Lembrete para compras também funciona.
- **Lembrete sem texto da IA** usa a transcrição.
- **Teste de mudança de hora:** o `FakeTimeProvider` não volta no tempo, então a hora inexistente é testada em 28/03/2027 (a próxima mudança depois do relógio dos testes); as de 2026 estão cobertas nos testes diretos do `HorarioFalado`.
- **Não tratado / validar à mão:** a IA resolver "amanhã de manhã", "sexta à noite" e "daqui a 2 horas" a partir do "Agora" do prompt é a parte que só um teste com a API de verdade mostra; o que o Marvim faz com o resultado (9h/15h/20h, passado, hora inexistente) está todo coberto sem IA.
