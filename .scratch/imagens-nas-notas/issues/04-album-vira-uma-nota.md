# 04: Álbum vira uma Nota só

**What to build:** Várias imagens enviadas de uma vez (mensagens com o mesmo `media_group_id`) viram uma Nota só, com um Anexo por imagem, na ordem de chegada, e uma única resposta. Uma legenda que chega numa imagem posterior entra no corpo e nas Categorias sem renomear a Nota. Ver `../spec.md`, "Álbum" e "Duplicatas".

**Blocked by:** 01, 03

**Status:** ready-for-agent

- [x] A primeira imagem do álbum cria a Nota com `telegram_media_group_id` e `telegram_message_ids` (lista) no frontmatter, e responde "✅ Nota criada" (com Categorias e novo Hub, como hoje)
- [x] As imagens seguintes encontram a Nota pela `telegram_media_group_id` na Inbox, gravam o próprio Anexo (mesmo nome-base, sufixo seguinte), acrescentam a linha `![[Anexos/…]]` no fim do corpo, registram o id em `telegram_message_ids` e não respondem (`Resposta.Nenhuma`)
- [x] Uma legenda que chega numa imagem posterior é acrescentada ao corpo, antes das imagens; as Hashtags dela entram em `tags`/`categorias` e criam Hub se for preciso; o nome do arquivo da Nota não muda
- [x] A atualização da Nota é atômica (arquivo temporário + `File.Replace`) e preserva o que o usuário tiver editado no resto do arquivo
- [x] Uma imagem de álbum reprocessada (id já em `telegram_message_ids`) não baixa nem grava de novo
- [x] Se a Nota do álbum já saiu da Inbox, a imagem seguinte cria uma Nota nova (caso raro, aceito)
- [x] Testes do handler: álbum de 3 fotos com legenda na primeira (uma Nota, três Anexos na ordem, uma resposta), legenda com Hashtag na segunda foto, reprocessamento de uma foto do meio, Nota editada à mão entre duas fotos preservada

## Comments

Concluída: 388 testes passam (28 novos, em `TelegramUpdateHandlerTests.Album.cs`). Decisões e pontos que a revisão levantou:
- **Formato da Nota de álbum:** a primeira imagem escreve `telegram_message_id`, `telegram_media_group_id`, `telegram_message_ids: [1]` e, se a legenda tem Hashtags, `tags` e `categorias`, nessa ordem. As seguintes acham a Nota pela linha exata `telegram_media_group_id: <id>` (então `G1` e `G10` não se confundem) e acrescentam o id à lista (`[1, 12]` não faz a mensagem 2 parecer já guardada). `Exists` (primeira imagem) e `HasAlbumMessage` (imagens do meio) cobrem o reprocessamento; só a primeira responde, as outras devolvem `Resposta.Nenhuma`.
- **Listas em bloco do Obsidian (risco real encontrado na revisão):** ao editar propriedades na interface, o Obsidian reescreve `tags: [a]` como `tags:` seguido de linhas `- a`. `NotaDeAlbum` lê as duas formas, além de valor escalar (`tags: a`) e aspas simples ou duplas, e reescreve a propriedade em uma linha, removendo as linhas `- item` antigas (sem elas ficariam soltas, YAML inválido e ids perdidos).
- **O resto do arquivo é do usuário:** propriedades acrescentadas, texto e o padrão de quebra de linha (CRLF ou LF) são preservados; o link vai para o fim (depois de texto que o usuário tenha escrito). A atualização é atômica (`VaultFiles.ReplaceAtomicallyAsync`, que o `LembreteStore` passou a usar também). Uma edição feita no Obsidian entre a leitura e a troca do arquivo se perde (janela de milissegundos).
- **Legenda posterior:** vira um parágrafo antes da primeira imagem do Marvim; sem nenhuma imagem do Marvim no corpo (o usuário as tirou), vai para o fim, com uma linha em branco antes do link. Legenda só com espaços é ignorada. Hashtags repetidas não duplicam tags nem Categorias; o nome do arquivo da Nota não muda.
- **Nome dos Anexos seguintes:** parte do nome do arquivo da Nota sem o sufixo " (2)", " (3)"… que ela ganhou por colisão (`Recibo (2).md` → Anexos `Recibo`, `Recibo (2)`, `Recibo (3)`, e não `Recibo (2) (2)`). Se o usuário renomear a Nota no meio de um álbum, o nome-base muda daí em diante.
- **Retentativa e limpeza:** o download tem as 3 tentativas do ticket 03; a atualização da Nota também (uma trava passageira do Obsidian ou de um antivírus não perde a imagem). Frontmatter estragado não é tentado de novo. Se a atualização falha de vez ou o bot é desligado, o Anexo recém-gravado é apagado. A pasta `Anexos/` e o `.tmp` não ficam com lixo.
- **Inbox ilegível = erro, e não Nota nova (decisão de propósito):** se algum arquivo da Inbox não pôde ser lido (preso pelo Obsidian) e o álbum não aparece entre os outros, `FindAlbum` falha e a imagem responde "❌ Erro ao salvar nota", em vez de concluir que a Nota não existe e partir o álbum em duas Notas. Efeito colateral: um arquivo qualquer travado na Inbox derruba a captura da primeira imagem de um álbum até ser liberado.
- **Ordem de chegada:** vale a ordem em que as mensagens chegam. Se a foto 2 chegar antes da 1, ela cria a Nota e responde; o título da Nota sai da legenda dela (ou "Imagem") e a legenda da foto 1, quando chega, entra antes das imagens.
- **Glossário:** novo termo **Álbum**.
- **Não tratado:** se o processo cair entre gravar o Anexo e atualizar a Nota, o Anexo fica solto e a mensagem reprocessada gera outro. `HasAlbumMessage` devolve `false` em erro de leitura (pode deixar uma imagem reprocessada passar). A Inbox é varrida até três vezes por imagem (aceitável para uma Inbox pequena).
- **Validar à mão no Telegram:** mande 3 fotos de uma vez (selecione várias na galeria), com legenda em uma delas, e veja uma Nota só no Obsidian com as 3 imagens e uma única resposta do bot; repita sem legenda.
