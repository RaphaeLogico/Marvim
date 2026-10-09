# 05: Cancelar um Lembrete

**What to build:** O botão `Cancelar` da confirmação passa a funcionar enquanto o Lembrete está `aguardando_horario` ou `pendente`. Cliques velhos recebem um toast, e um cancelamento concorrente com o disparo termina sempre num estado válido. Ver `../spec.md`, "Cancelar", "Cliques velhos e duplos" e "Concorrência".

**Blocked by:** 03

**Status:** ready-for-agent

- [x] `Cancelar` num Lembrete `aguardando_horario` ou `pendente` grava `status: cancelado` e edita a mensagem para "❌ Lembrete cancelado", sem botões
- [x] `Cancelar` num Lembrete `enviado` responde "Esse Lembrete já foi enviado". Num já `cancelado`, responde "Esse Lembrete já foi cancelado". Num inexistente, responde "Esse Lembrete não existe mais". Nenhum desses casos muda o Vault
- [x] O bot nunca apaga o arquivo do Lembrete
- [x] Testes do handler: `Cancelar` em cada estado
- [x] Teste de concorrência: tick e `Cancelar` ao mesmo tempo sobre o mesmo Lembrete, e o arquivo termina `enviado` ou `cancelado`, com frontmatter íntegro

## Comments

Concluída: 239 testes passam (13 novos, no handler; um teste provisório do ticket 02 que só encerrava o "carregando" foi substituído). Decisões e pontos que a revisão levantou:
- **Cancelar vale para `aguardando_horario` e `pendente`:** grava `status: cancelado`, deixa o arquivo no Vault (o bot nunca apaga) e edita a mensagem para "❌ Lembrete cancelado", sem teclado (editar o texto sem `reply_markup` remove o teclado inline no Telegram; isso depende do worker e precisa ser conferido à mão).
- **Toasts, sem mudar o arquivo:** `enviado` → "Esse Lembrete já foi enviado"; `cancelado` → "Esse Lembrete já foi cancelado"; inexistente → "Esse Lembrete não existe mais". **`falhou` não estava na spec:** o texto é "Esse Lembrete não pode mais ser cancelado" (decisão minha). O `CancelAsync` é exaustivo: um estado novo lança em vez de ser cancelado em silêncio.
- **Cancelar durante o envio:** se o toque chega depois de o disparo reler o Lembrete e antes de gravar `enviado`, o aviso sai mesmo assim (já estava a caminho), mas o arquivo termina `cancelado`: o `MarkSentAsync` só troca quem ainda está `pendente`. O teste fixa isso, e a revisão do ticket 04 já cobria a falha transitória pelo mesmo caminho.
- **Teste de concorrência:** 60 Lembretes vencidos, o tick e 60 Cancelar em paralelo no mesmo `LembreteStore`. Cada arquivo termina `enviado` ou `cancelado`, com o frontmatter inteiro, e a resposta ao Cancelar é coerente com o estado final ("já foi enviado" ↔ `enviado`; "❌ Lembrete cancelado" ↔ `cancelado`). Não é determinístico (depende do escalonamento) e não exige ver os dois desfechos; mesmo assim, sem o lock ele falhou nas 3 execuções em que o removi, e passou 6 vezes seguidas com o código correto. A garantia determinística é a do teste anterior (cancelar no meio do envio), que pega a falta da checagem "ainda pendente".
- **Fake de envio único:** `FakeEnvio` virou um arquivo dos testes, seguro entre threads, e os dois fakes que eu tinha criado para este ticket foram removidos.
- **Não tratado:** um arquivo da pasta que não possa ser lido (preso pelo Obsidian) faz o Cancelar de qualquer Lembrete que não apareça antes dele na busca responder "Erro ao salvar lembrete" (a mesma decisão do ticket 02). Um Lembrete com frontmatter inválido (editado à mão) responde "não existe mais", que é enganoso nesse caso. Se a gravação funciona mas a edição da mensagem falha no worker, a mensagem fica com o teclado antigo e o segundo toque só mostra o toast.
- **Validar à mão no Telegram (celular e Desktop):** tocar em `Cancelar` na confirmação deve trocar a mensagem por "❌ Lembrete cancelado" sem botões; o arquivo em `Lembretes/` fica `cancelado`; tocar de novo num botão antigo só mostra o aviso; um Lembrete cancelado não chega no horário.
