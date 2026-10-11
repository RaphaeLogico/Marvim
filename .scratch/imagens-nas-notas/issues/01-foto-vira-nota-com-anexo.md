# 01: Foto vira Nota com Anexo

**What to build:** Uma foto comprimida (`Message.Photo`), com ou sem legenda, vira uma Nota na Inbox com a imagem guardada como Anexo em `Anexos/` e mostrada na Nota por `![[Anexos/…]]`. A legenda funciona como o texto (título, Hashtags, Categorias, Hub). Ver `../spec.md`, "Pasta e nome do Anexo", "Formato da Nota", "Legenda" e "Download".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [x] Porta `IArquivosDoTelegram` (download de um `file_id` para um `Stream`), com a implementação real sobre o `ITelegramBotClient` registrada no DI e passada ao handler
- [x] Foto: usa o maior tamanho de `Message.Photo`, baixa pela porta e grava em `Anexos/` (pasta criada se preciso) como `<nome-base da Nota>.jpg`, com sufixo ` (2)`… em colisão, sem nunca sobrescrever
- [x] A Nota tem o frontmatter de hoje e o corpo: legenda, linha em branco, `![[Anexos/<arquivo>]]`; sem legenda, o corpo é só a linha da imagem
- [x] Título pela legenda, com as regras de hoje; sem legenda (ou legenda só com Hashtags), o título é "Imagem"
- [x] Hashtags da legenda viram `tags`/`categorias`, com Hub e Apelidos, e a resposta é a mesma de um texto ("✅ Nota criada · …")
- [x] Legenda começando com `/` vira Nota normal, não comando
- [x] Ordem: Anexo gravado antes da Nota; se a Nota falhar, o Anexo é apagado
- [x] Testes do handler com Vault temporário e `IArquivosDoTelegram` falso: foto com legenda, sem legenda, com Hashtags (Categoria e novo Hub), colisão de nome do Anexo, conteúdo exato da Nota e bytes exatos do Anexo, falha ao gravar a Nota sem Anexo órfão

## Comments

Concluída: 311 testes passam (13 novos nos testes do handler, mais os 2 de foto que saíram da teoria de recusas). Decisões e pontos que a revisão levantou:
- **Fluxo:** `AnexoStore.SaveAsync` baixa a imagem direto para `Anexos/<nome-base da Nota>.jpg` (nome final com sufixo ` (2)`… se ocupado, escolhido de forma independente do da Nota), e só então a Nota é composta com o link `![[Anexos/<nome final>]]`. Se a Nota não puder ser gravada, ou se o bot for desligado entre o Anexo e a Nota, o Anexo é apagado. Um download cancelado no meio não deixa arquivo parcial.
- **Reutilização:** `VaultFiles.WriteNewFileAsync` ganhou a versão por `Stream` (extensão e escrita à escolha) e a de texto passou a usá-la; `NotaComposer` ganhou `FileStemFor` (o nome-base, com título de reserva "Imagem") e os parâmetros `fallbackTitle` e `anexos` no `Compose`. A foto escolhida é a de maior área em pixels, desempatando pelo maior `FileSize`.
- **Adiantado do ticket 03:** a checagem de mensagem já salva antes de baixar (`InboxStore.Exists`). Sem ela, uma foto reprocessada gravaria um Anexo e a Nota seria descartada como duplicata, deixando uma imagem órfã. Ficam para o 03 a retentativa do download, o limite de 20 MB e os testes de falha transitória. `Exists` devolve `false` em erro de disco, e a gravação que vem a seguir responde com o erro de gravação.
- **`ThrowIfCancellationRequested` no início do `WriteNewFileAsync`:** vale também para Notas e Lembretes (não cria arquivo se o bot já está desligando).
- **O texto "Por enquanto só aceito texto" não mudou** (documentos sem tipo de imagem continuam recusados com ele); o texto novo é do ticket 02.
- **Não tratado:** se o processo cair entre gravar o Anexo e gravar a Nota, o Anexo fica órfão e a mensagem reprocessada gera outro, com sufixo ` (2)`. Uma legenda só com espaços deixaria linhas em branco antes do link (o Telegram corta os espaços da legenda). `TextOnlyReply` fica impreciso até o ticket 02.
- **Validar à mão (fora dos testes automatizados):** `TelegramArquivos` (`GetFile` + `DownloadFile` do Telegram.Bot 22) e a imagem aparecendo dentro da Nota no Obsidian. Mande uma foto com legenda e uma sem legenda, abra a Nota na Inbox e veja a imagem no corpo; confira `Anexos/`.
