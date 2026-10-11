# 01: Foto vira Nota com Anexo

**What to build:** Uma foto comprimida (`Message.Photo`), com ou sem legenda, vira uma Nota na Inbox com a imagem guardada como Anexo em `Anexos/` e mostrada na Nota por `![[Anexos/…]]`. A legenda funciona como o texto (título, Hashtags, Categorias, Hub). Ver `../spec.md`, "Pasta e nome do Anexo", "Formato da Nota", "Legenda" e "Download".

**Blocked by:** nenhum

**Status:** ready-for-agent

- [ ] Porta `IArquivosDoTelegram` (download de um `file_id` para um `Stream`), com a implementação real sobre o `ITelegramBotClient` registrada no DI e passada ao handler
- [ ] Foto: usa o maior tamanho de `Message.Photo`, baixa pela porta e grava em `Anexos/` (pasta criada se preciso) como `<nome-base da Nota>.jpg`, com sufixo ` (2)`… em colisão, sem nunca sobrescrever
- [ ] A Nota tem o frontmatter de hoje e o corpo: legenda, linha em branco, `![[Anexos/<arquivo>]]`; sem legenda, o corpo é só a linha da imagem
- [ ] Título pela legenda, com as regras de hoje; sem legenda (ou legenda só com Hashtags), o título é "Imagem"
- [ ] Hashtags da legenda viram `tags`/`categorias`, com Hub e Apelidos, e a resposta é a mesma de um texto ("✅ Nota criada · …")
- [ ] Legenda começando com `/` vira Nota normal, não comando
- [ ] Ordem: Anexo gravado antes da Nota; se a Nota falhar, o Anexo é apagado
- [ ] Testes do handler com Vault temporário e `IArquivosDoTelegram` falso: foto com legenda, sem legenda, com Hashtags (Categoria e novo Hub), colisão de nome do Anexo, conteúdo exato da Nota e bytes exatos do Anexo, falha ao gravar a Nota sem Anexo órfão
