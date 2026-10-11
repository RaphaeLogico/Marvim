# 02: Imagem enviada como arquivo e o que continua recusado

**What to build:** Uma imagem enviada "como arquivo" (`Message.Document` com `MimeType` `image/*`) vira Nota com Anexo como a foto, mantendo a qualidade e a extensão originais. Vídeo, áudio, voz, sticker, PDF e outros documentos continuam recusados, com o texto novo "Por enquanto só aceito texto e imagens". Ver `../spec.md`, "O que é imagem".

**Blocked by:** 01

**Status:** ready-for-agent

- [x] `Document` com `MimeType` `image/*` é tratado como imagem; a extensão vem do nome do arquivo e, sem nome, do tipo (`png`, `jpg`, `webp`, `gif`, `heic`; outro → `.img`)
- [x] `Document` que não é imagem (PDF, zip…) é recusado
- [x] A resposta para conteúdo não aceito passa de "Por enquanto só aceito texto" para "Por enquanto só aceito texto e imagens" (os testes atuais de foto, sticker, voz etc. são adaptados: foto deixa de ser recusada)
- [x] Testes do handler: `image/png` com nome `print.png`, `image/webp` sem nome, `application/pdf` recusado, vídeo, voz e sticker recusados com o texto novo

## Comments

Concluída: 347 testes passam (36 novos: 17 da extensão, 8 de documentos recusados, mais imagem como arquivo com e sem legenda, reprocessamento e usuário de fora). Decisões e pontos que a revisão levantou:
- **Extensão: diverge do texto da spec de propósito, por segurança.** A spec dizia "a extensão vem do nome do arquivo". O nome vem do remetente, então só entra no Vault uma extensão de imagem **conhecida** (`.jpg .jpeg .png .gif .webp .heic .heif .bmp .tif .tiff .avif`, em minúsculas); qualquer outra (`foto.exe`, `foto.png.exe`, nome sem extensão) cai para o tipo MIME (`image/png` → `.png` …) e, se o tipo também não é conhecido, `.img`. Uma única tabela de formatos (`ExtensaoDeImagem`) alimenta as duas consultas.
- **Quando é imagem:** `Document` com `MimeType` começando por `image/` (sem distinguir maiúsculas, e mais que só `image/`). A foto comprimida (`Photo`) tem prioridade e sempre é `.jpg`.
- **Recusas:** vídeo, áudio, voz, nota de vídeo, sticker, animação (o GIF do Telegram chega como `Animation`, em geral MP4) e qualquer documento que não seja imagem (PDF, zip, texto, tipo ausente) respondem "Por enquanto só aceito texto e imagens", sem baixar nada. A constante do handler passou de `TextOnlyReply` para `UnsupportedContentReply`. Um `Document` com `image/gif` (GIF enviado como arquivo) vira Anexo `.gif`, animado.
- **`.svg` fica de fora de propósito:** `image/svg+xml` cai em `.img` (a spec manda "outro → `.img`"); SVG pode carregar script, então o Marvim não o guarda como imagem. **HEIC:** é guardado como `.heic`, mas o Obsidian desktop pode não mostrá-lo dentro da Nota (o link aparece, a imagem não); o Telegram costuma converter a foto de iPhone para JPEG, e "como arquivo" pode manter HEIC. Se isso incomodar, a conversão fica fora do escopo da spec.
- **Também aceito além da lista da spec:** `.jpeg`, `.heif`, `.bmp`, `.tif/.tiff`, `.avif` (custo zero, mesma tabela).
- **Validar à mão:** mande uma imagem "como arquivo" (anexo → arquivo, no celular) e veja a Nota no Obsidian com a imagem no corpo e a extensão original em `Anexos/`.
