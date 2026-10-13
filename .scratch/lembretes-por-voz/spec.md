# Épico: Lembretes por voz

Status: needs-triage

Depende do épico `../listas-de-compras-com-ia/spec.md`: fundação de IA (ticket 01), armazém de Confirmações (04) e voz com correção por reply (07).

## Problem Statement

Criar um Lembrete hoje exige digitar `/lembrete`, o texto, e depois escolher o horário nos botões ou no Mini App. O seletor do Mini App não ficou bom no celular. Quero dizer num áudio "me lembra amanhã de manhã de ligar pro banco" e ter o Lembrete agendado depois de conferir, sem passar por botões de horário.

## Solution

Quando a interpretação de uma mensagem de voz é `lembrete`, a prévia mostra o texto e o horário entendido, e o Confirmar cria o Lembrete já `pendente`, com o botão Cancelar de sempre. O horário vem da fala: data e hora explícitas, relativas ("daqui a 2 horas") ou um período ("de manhã" = 9h, "à tarde" = 15h, "à noite" = 20h). **Sem horário identificável, o bot não grava**: a prévia vem sem Confirmar e pede uma correção por reply. O Mini App e o teclado de horários não aparecem no fluxo por voz.

## User Stories

1. Como usuário, quero dizer "me lembra amanhã às 10 de ligar pro banco" e, depois de confirmar, ter o Lembrete agendado para amanhã às 10h.
2. Como usuário, quero dizer "de manhã", "à tarde" ou "à noite" e ter 9h, 15h ou 20h.
3. Como usuário, quero dizer "às 15h …" sem o dia e ter hoje, se ainda não passou, ou amanhã.
4. Como usuário, quero dizer "daqui a 2 horas" ou "sexta à noite" e ter o horário calculado a partir de agora em Lisboa.
5. Como usuário, quero que um áudio sem horário (ou só com o dia) não crie Lembrete, e que o bot me peça o dia e a hora.
6. Como usuário, quero corrigir o horário ou o texto respondendo à prévia com outro áudio ou texto.
7. Como usuário, quero, depois de confirmar, a mesma mensagem de agendado com o botão Cancelar do `/lembrete`.

## Implementation Decisions

- **Intenção:** os campos `texto`, `quando` e `periodo` da `Intencao` (ver o épico de compras). `quando` é uma hora de parede **sem fuso** em um de três formatos: data e hora (`2026-10-14T10:00`), só a data (`2026-10-14`) ou só a hora (`10:00`, quando a fala não diz o dia). Ele já vem resolvido pela LLM a partir de expressões relativas e de "agora em Lisboa", que vai no prompt. `periodo` é `manha | tarde | noite | null`. A LLM não aplica os horários padrão nem valida nada.
- **Resolução do horário** (classe pura em C#, `HorarioFalado`, testável sem LLM):
  - data + hora → esse instante;
  - data + período → a data às 9h / 15h / 20h;
  - só hora → hoje, se ainda não passou; senão amanhã;
  - só período, sem dia → hoje, se ainda não passou; senão amanhã;
  - só data, sem hora nem período → **sem horário**;
  - nada → **sem horário**;
  - hora inexistente na mudança de hora (`FusoLisboa.TryAtWallClock` falha) ou instante no passado → **sem horário**, com o motivo na prévia.
- **Prévia com horário:**
  ```
  🎙️ "me lembra amanhã de manhã de ligar pro banco"
  → ⏰ Ligar pro banco · ter 14/10 09:00
  Responda a esta mensagem com outro áudio ou texto para corrigir.
  ```
  Os botões são `✅ Confirmar` e `❌ Descartar` (os mesmos `voz:` do épico de compras).
- **Prévia sem horário:** "⏰ Ligar pro banco · não identifiquei quando te lembrar. Responda a esta mensagem com outro áudio ou texto dizendo o dia e a hora", ou o motivo ("esse horário já passou", "esse horário não existe por causa da mudança de hora"). Só há o botão `❌ Descartar`; a Confirmação é guardada mesmo assim, para a correção ter a fala anterior como contexto.
- **Confirmar:** cria o Lembrete pelo `LembreteStore` (`CreateOrGetAsync` com o id e a data da mensagem que originou a Confirmação, depois `ScheduleAsync` com o instante) e edita a prévia para o texto de `LembreteMensagens.Agendado` com o `CancelarButton`. Se o horário passou entre a prévia e o toque, o toast é "Esse horário já passou" e a prévia é refeita sem Confirmar. A falha do Vault dá o toast "❌ Erro ao salvar lembrete"; a Confirmação continua.
- **Sem Mini App e sem teclado de horários** no fluxo por voz. O Lembrete nunca fica `aguardando_horario` por causa de um áudio.
- **Disparo, cancelamento e persistência:** sem mudança (ADR 0001); o Lembrete criado por voz é igual aos outros.

### Fora do escopo

Lembretes recorrentes, vários Lembretes num áudio, horários padrão configuráveis (9/15/20 são constantes), mudar o `/lembrete` de texto. O Mini App só no PC é o ticket 03, para triagem.

## Testing Decisions

- **`HorarioFalado`:** testes diretos para cada linha da resolução, com `FakeTimeProvider` em horários de borda (23h59, a véspera e o dia da mudança de hora, o período que já passou hoje).
- **Handler:** com o fake da `IInterpretacaoDeFala` devolvendo a `Intencao` pronta. Cobrir:
  - prévia com e sem horário;
  - Confirmar criando o arquivo em `Lembretes/` com `status: pendente` e `remind_at` exatos;
  - Confirmar depois de o horário passar;
  - correção por reply trocando o horário;
  - Descartar;
  - falha do Vault.
- **Prior art:** `TelegramUpdateHandlerTests.Lembretes.cs` e `DisparoDeLembretesTests.cs`.

## Further Notes

- Vocabulário: **Lembrete**, **Confirmação** (ver `GLOSSARY.md`).
- Os horários 9h, 15h e 20h foram escolhidos pelo usuário na sessão de 2026-10-13.

## Como ficou a implementação

Os tickets 01 e 02 estão concluídos; o 03 (Mini App só no PC) segue `needs-info`. O que difere do desenho acima:

- **O horário é resolvido uma vez, na prévia**, e fica na Confirmação: o que o usuário viu é o que vale no Confirmar. Se ele passou entre a prévia e o toque, a prévia vira a de "sem horário" (toast "Esse horário já passou"); nunca vira "amanhã" em silêncio.
- **A prévia usa o formato do `LembreteMensagens.Quando`** ("sex 09/10 às 09:00"), o mesmo da confirmação de agendamento.
- **A prévia sem horário traz a dica "…dizendo o dia e a hora."**, e a leitura da prévia de volta (correção por resposta) reconhece as duas dicas pelo começo comum.
- **Descartar cancela, de melhor esforço, um Lembrete aguardando horário** que uma tentativa de Confirmar que falhou possa ter deixado no Vault.
- **`HorarioFalado`** devolve um `HorarioResolvido` (instante ou motivo) e nunca lança; está coberto sem IA, com as bordas das mudanças de hora.

