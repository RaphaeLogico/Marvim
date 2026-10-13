# 01: Resolver o horário falado (`HorarioFalado`)

**What to build:** uma classe pura que recebe `quando` (data e hora, só data ou só hora, sem fuso), `periodo` (`manha | tarde | noite | null`) e "agora em Lisboa", e devolve o instante do Lembrete ou "sem horário" com o motivo. Ver `../spec.md`, "Resolução do horário".

**Blocked by:** nenhum

**Status:** needs-triage

- [x] Data + hora → esse instante (hora de parede de Lisboa via `FusoLisboa.TryAtWallClock`)
- [x] Data + período → 9h / 15h / 20h nessa data (constantes nomeadas)
- [x] Só hora ou só período → hoje, se ainda não passou; senão amanhã
- [x] Só data, ou nada → sem horário ("não identifiquei quando")
- [x] Instante no passado → sem horário ("esse horário já passou"); hora inexistente na mudança de hora → sem horário ("esse horário não existe por causa da mudança de hora")
- [x] `quando` em formato inválido → sem horário (nunca lança)
- [x] Testes diretos com `FakeTimeProvider` em bordas: 23h59, período já passado hoje, véspera e dia da mudança de hora (março e outubro)

## Comments

Concluída: 948 testes passam e 2 ficam pulados; 53 novos em `HorarioFaladoTests.cs`, todos sem IA nem disco. Decisões e pontos que valem registro:
- **API:** `HorarioFalado.Resolver(quando, periodo, agoraEmLisboa)` devolve um `HorarioResolvido` (`Horario` + `Ok`, ou `Motivo`). Nunca lança. Os tipos `PeriodoDoDia` e `Intencao` vieram do ticket 01 do outro épico.
- **Regras:** data + hora → esse instante (o período é ignorado quando há hora); data + período → 9h, 15h ou 20h (constantes `HoraDaManha`, `HoraDaTarde`, `HoraDaNoite`); só a hora ou só o período → hoje se vem depois de agora, senão amanhã (agora mesmo conta como passado); só a data, vazio ou formato desconhecido → "não identifiquei quando te lembrar". O "dia de hoje" é o de Lisboa, mesmo que o `agora` venha em UTC.
- **Passado e hora inexistente:** data explícita no passado → "esse horário já passou"; uma hora que o relógio pula (29/03/2026, 01:00–01:59) → "esse horário não existe por causa da mudança de hora", também no "só a hora" quando o dia que cai nela é hoje ou amanhã. Uma hora repetida na volta do relógio (25/10/2026, 01:30) vale a primeira, a do horário de verão, como no seletor do Mini App. O offset de cada dia (+00:00 no inverno, +01:00 no verão) é o do próprio dia, não o de agora (testado atravessando a mudança de hora).
- **Formatos aceitos do `quando`:** `yyyy-MM-ddTHH:mm[:ss]` (ou com espaço no lugar do `T`), `yyyy-MM-dd` e `H:mm[:ss]`. Um sufixo `Z` ou `±hh:mm` que a IA ponha, apesar do pedido, é ignorado (continua hora de parede de Lisboa). Números impossíveis (mês 13, 25:00, minuto 61) invalidam tudo, em vez de aproveitar uma metade.
- **Não tratado:** expressões relativas ("daqui a 2 horas", "sexta à noite") não são entendidas aqui: é a IA que as resolve para uma data e hora a partir do "agora em Lisboa" que o prompt leva (ticket 02).
