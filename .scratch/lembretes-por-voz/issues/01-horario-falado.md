# 01: Resolver o horário falado (`HorarioFalado`)

**What to build:** uma classe pura que recebe `quando` (data e hora, só data ou só hora, sem fuso), `periodo` (`manha | tarde | noite | null`) e "agora em Lisboa", e devolve o instante do Lembrete ou "sem horário" com o motivo. Ver `../spec.md`, "Resolução do horário".

**Blocked by:** nenhum

**Status:** needs-triage

- [ ] Data + hora → esse instante (hora de parede de Lisboa via `FusoLisboa.TryAtWallClock`)
- [ ] Data + período → 9h / 15h / 20h nessa data (constantes nomeadas)
- [ ] Só hora ou só período → hoje, se ainda não passou; senão amanhã
- [ ] Só data, ou nada → sem horário ("não identifiquei quando")
- [ ] Instante no passado → sem horário ("esse horário já passou"); hora inexistente na mudança de hora → sem horário ("esse horário não existe por causa da mudança de hora")
- [ ] `quando` em formato inválido → sem horário (nunca lança)
- [ ] Testes diretos com `FakeTimeProvider` em bordas: 23h59, período já passado hoje, véspera e dia da mudança de hora (março e outubro)

## Comments
