# 02: Agendar um Lembrete com botões rápidos

**What to build:** O comando `/lembrete <texto>` grava um Lembrete `aguardando_horario` em `Lembretes/` e responde com os botões de horário. Tocar num botão calcula o horário em Lisboa, grava `pendente` com `remind_at` e edita a mensagem para a confirmação. Ainda não há disparo nem `Cancelar` funcional. Ver `../spec.md`, "Persistência" até "Confirmação" e "Entrada inválida e duplicata".

**Blocked by:** 01

**Status:** ready-for-agent

- [x] `LembreteStore` (singleton) grava em `Lembretes/` na raiz do Vault, criando a pasta, com o nome `yyyy-MM-dd HHmm - <título>.md` pela data de criação, as mesmas regras de título e sanitização da Nota e sufixo ` (2)`… em colisão
- [x] Frontmatter exatamente no formato da spec (`created`, `source`, `telegram_message_id`, `status`, `remind_at`, `tentativas`, `proxima_tentativa`), seguido de uma linha em branco e do texto após `/lembrete `, em UTF-8 sem BOM
- [x] O teclado inline tem `+15m`, `+30m`, `+1h`, `Hoje 20:00` (só antes das 20:00 em Lisboa) e `Amanhã 09:00`, com `callback_data` no formato `lem:<messageId>:<escolha>` e no máximo 64 bytes
- [x] O clique calcula o horário pelo `TimeProvider`: relativos a partir do clique, absolutos em `Europe/Lisbon`. `Hoje 20:00` clicado depois das 20:00 responde com o toast "Esse horário já passou" e não muda nada
- [x] A troca para `pendente` é atômica (arquivo temporário + `File.Replace`) e serializada por um `SemaphoreSlim`, conferindo o status atual antes de gravar
- [x] A confirmação edita a mensagem dos botões para "⏰ Lembrete agendado para <ddd dd/MM> às <HH:mm>", com só o botão `Cancelar`, e responde ao callback
- [x] Um clique num Lembrete que já não está `aguardando_horario` responde com o toast "Esse Lembrete já foi agendado". Um Lembrete não encontrado responde "Esse Lembrete não existe mais"
- [x] `/lembrete` sem texto (inclusive `/lembrete@bot`) responde "Use /lembrete <texto>"
- [x] Um `/lembrete` reprocessado (mesmo `telegram_message_id`) não cria outro arquivo e reenvia o teclado ou a confirmação, conforme o status
- [x] O texto do Lembrete não vira Nota, não ganha Categorias e não cria Hub
- [x] Testes do handler com `FakeTimeProvider` e Vault temporário: frontmatter exato nos dois estados, os cinco atalhos, teclado com e sem `Hoje 20:00`, `Amanhã 09:00` no dia da mudança de horário, clique duplo, sem texto, duplicata e Lembrete inexistente

## Comments

Concluída: 181 testes passam (35 novos, todos no handler). Decisões e pontos que a revisão levantou:
- **Refatoração prévia (sem mudar comportamento):** a gravação "nunca sobrescreve" do `InboxStore` virou `VaultFiles.WriteNewFileAsync` (devolve o caminho), o delimitador `---` virou `VaultFiles.FrontmatterDelimiter`, e `FusoLisboa` ganhou `ToLisbon`, `At` (hora de parede de Lisboa com o offset do dia) e `Iso`. O `NotaComposer` passou a usá-los, e o `TitleFrom` ficou `internal` para o Lembrete reaproveitar título e sanitização.
- **Textos que a spec não definia:** "⏰ Quando devo te lembrar?" (acima dos botões) e "❌ Erro ao salvar lembrete" (resposta e toast quando a gravação falha; sem retentativas, ao contrário da Nota).
- **Ordem das checagens no clique:** primeiro existe?, depois ainda aguarda horário?, e só então o horário já passou? Assim um botão velho num Lembrete já agendado diz "já foi agendado" mesmo depois das 20:00. A regra "nunca agendar no passado" é geral (`remindAt <= now`), não só do `Hoje 20:00`.
- **Leitura que falha:** se um arquivo de `Lembretes/` não pôde ser lido (o Obsidian pode estar segurando-o) e o Lembrete não aparece entre os outros, a busca falha em vez de concluir que ele não existe. Isso evita um segundo arquivo para o mesmo `telegram_message_id` e um "não existe mais" enganoso. A resposta é o erro de gravação.
- **Reescrita coerente com a leitura:** o leitor e o reescritor aceitam o mesmo `---` com espaços no fim, e uma chave que o usuário apagou (`remind_at:`) é recriada antes do `---` final, preservando CRLF.
- **Cultura:** `dd/MM` e `HH:mm` do texto de confirmação usam `InvariantCulture`; os dias da semana são uma lista fixa (`seg`, `ter`…), sem depender da cultura do processo.
- **`FakeTimeProvider` não volta no tempo:** o caso do início do horário de verão usa 2027-03-27 (o relógio de teste começa em 2026-10-08).
- **Para o ticket 03:** `remind_at` sem offset (editado à mão) hoje é interpretado no fuso da máquina; o disparo deve tratá-lo como hora de Lisboa. O `TimeProvider` ainda não chega ao `NotaComposer` (ele só usa a data da mensagem).
- **Não tratado:** uma edição feita no Obsidian entre a leitura e a troca do arquivo se perde (janela de milissegundos, e o lock em memória não a cobre). Cada `/lembrete` e cada clique relê `Lembretes/` inteira (aceitável para dezenas de arquivos). O handler recebe `vaultPath` e também o `LembreteStore`, que tem o seu: os dois vêm da mesma configuração.
- **Validar à mão no Telegram (celular e Desktop):** a edição da mensagem dos botões e o toast dependem do worker, que não tem teste automatizado.

Correções de 2026-10-13, achadas na revisão geral do código:
- **Teclado velho:** `Hoje 20:00` e `Amanhã 09:00` passaram a contar a partir do dia em que o teclado foi enviado (a data da mensagem dos botões, `callback.Message.Date`), não do dia do toque. Antes, um teclado de ontem tocado hoje às 10:00 agendava `Hoje 20:00` para hoje sem avisar, e `Amanhã 09:00` tocado no dia seguinte caía um dia depois. Tocado tarde demais, o horário fica no passado e o toast é "Esse horário já passou" (vale também para o `Amanhã 09:00`, pela regra geral de nunca agendar no passado). `+15m`, `+30m` e `+1h` continuam contando a partir do toque.
- **Dia desconhecido:** uma mensagem antiga demais chega do Telegram com `"date": 0` (testado com o JSON da Bot API), e um toque sem a mensagem também conta como 1970: nos dois casos `Hoje` e `Amanhã` respondem "Esse horário já passou".
- **Referência do dia:** é a hora em que o Telegram registrou a mensagem, não a hora exata em que o teclado foi montado. Só um envio atrasado que cruze a meia-noite ou as 20:00 os separa; não tratado.
- **Duplicata com frontmatter inválido:** um `/lembrete` reprocessado cujo arquivo foi editado à mão para um `status` ou `remind_at` inválido não cria mais um segundo arquivo: o arquivo segue ignorado com aviso no log e o bot não responde (como num Lembrete já enviado ou cancelado). O Cancelar nesse arquivo continua respondendo "não existe mais" (ticket 05).
- **Não tratado:** um arquivo sem os delimitadores `---` ou com o `telegram_message_id` trocado por algo que não é número não é reconhecido como Lembrete (pode ser uma nota qualquer na pasta), então um `/lembrete` reprocessado da mesma mensagem ainda cria outro arquivo.
