# 04: Álbum vira uma Nota só

**What to build:** Várias imagens enviadas de uma vez (mensagens com o mesmo `media_group_id`) viram uma Nota só, com um Anexo por imagem, na ordem de chegada, e uma única resposta. Uma legenda que chega numa imagem posterior entra no corpo e nas Categorias sem renomear a Nota. Ver `../spec.md`, "Álbum" e "Duplicatas".

**Blocked by:** 01, 03

**Status:** ready-for-agent

- [ ] A primeira imagem do álbum cria a Nota com `telegram_media_group_id` e `telegram_message_ids` (lista) no frontmatter, e responde "✅ Nota criada" (com Categorias e novo Hub, como hoje)
- [ ] As imagens seguintes encontram a Nota pela `telegram_media_group_id` na Inbox, gravam o próprio Anexo (mesmo nome-base, sufixo seguinte), acrescentam a linha `![[Anexos/…]]` no fim do corpo, registram o id em `telegram_message_ids` e não respondem (`Resposta.Nenhuma`)
- [ ] Uma legenda que chega numa imagem posterior é acrescentada ao corpo, antes das imagens; as Hashtags dela entram em `tags`/`categorias` e criam Hub se for preciso; o nome do arquivo da Nota não muda
- [ ] A atualização da Nota é atômica (arquivo temporário + `File.Replace`) e preserva o que o usuário tiver editado no resto do arquivo
- [ ] Uma imagem de álbum reprocessada (id já em `telegram_message_ids`) não baixa nem grava de novo
- [ ] Se a Nota do álbum já saiu da Inbox, a imagem seguinte cria uma Nota nova (caso raro, aceito)
- [ ] Testes do handler: álbum de 3 fotos com legenda na primeira (uma Nota, três Anexos na ordem, uma resposta), legenda com Hashtag na segunda foto, reprocessamento de uma foto do meio, Nota editada à mão entre duas fotos preservada
