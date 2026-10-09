# 02: Agendar um Lembrete com botões rápidos

**What to build:** O comando `/lembrete <texto>` grava um Lembrete `aguardando_horario` em `Lembretes/` e responde com os botões de horário. Tocar num botão calcula o horário em Lisboa, grava `pendente` com `remind_at` e edita a mensagem para a confirmação. Ainda não há disparo nem `Cancelar` funcional. Ver `../spec.md`, "Persistência" até "Confirmação" e "Entrada inválida e duplicata".

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] `LembreteStore` (singleton) grava em `Lembretes/` na raiz do Vault, criando a pasta, com o nome `yyyy-MM-dd HHmm - <título>.md` pela data de criação, as mesmas regras de título e sanitização da Nota e sufixo ` (2)`… em colisão
- [ ] Frontmatter exatamente no formato da spec (`created`, `source`, `telegram_message_id`, `status`, `remind_at`, `tentativas`, `proxima_tentativa`), seguido de uma linha em branco e do texto após `/lembrete `, em UTF-8 sem BOM
- [ ] O teclado inline tem `+15m`, `+30m`, `+1h`, `Hoje 20:00` (só antes das 20:00 em Lisboa) e `Amanhã 09:00`, com `callback_data` no formato `lem:<messageId>:<escolha>` e no máximo 64 bytes
- [ ] O clique calcula o horário pelo `TimeProvider`: relativos a partir do clique, absolutos em `Europe/Lisbon`. `Hoje 20:00` clicado depois das 20:00 responde com o toast "Esse horário já passou" e não muda nada
- [ ] A troca para `pendente` é atômica (arquivo temporário + `File.Replace`) e serializada por um `SemaphoreSlim`, conferindo o status atual antes de gravar
- [ ] A confirmação edita a mensagem dos botões para "⏰ Lembrete agendado para <ddd dd/MM> às <HH:mm>", com só o botão `Cancelar`, e responde ao callback
- [ ] Um clique num Lembrete que já não está `aguardando_horario` responde com o toast "Esse Lembrete já foi agendado". Um Lembrete não encontrado responde "Esse Lembrete não existe mais"
- [ ] `/lembrete` sem texto (inclusive `/lembrete@bot`) responde "Use /lembrete <texto>"
- [ ] Um `/lembrete` reprocessado (mesmo `telegram_message_id`) não cria outro arquivo e reenvia o teclado ou a confirmação, conforme o status
- [ ] O texto do Lembrete não vira Nota, não ganha Categorias e não cria Hub
- [ ] Testes do handler com `FakeTimeProvider` e Vault temporário: frontmatter exato nos dois estados, os cinco atalhos, teclado com e sem `Hoje 20:00`, `Amanhã 09:00` no dia da mudança de horário, clique duplo, sem texto, duplicata e Lembrete inexistente
