# 02: Imagem enviada como arquivo e o que continua recusado

**What to build:** Uma imagem enviada "como arquivo" (`Message.Document` com `MimeType` `image/*`) vira Nota com Anexo como a foto, mantendo a qualidade e a extensão originais. Vídeo, áudio, voz, sticker, PDF e outros documentos continuam recusados, com o texto novo "Por enquanto só aceito texto e imagens". Ver `../spec.md`, "O que é imagem".

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] `Document` com `MimeType` `image/*` é tratado como imagem; a extensão vem do nome do arquivo e, sem nome, do tipo (`png`, `jpg`, `webp`, `gif`, `heic`; outro → `.img`)
- [ ] `Document` que não é imagem (PDF, zip…) é recusado
- [ ] A resposta para conteúdo não aceito passa de "Por enquanto só aceito texto" para "Por enquanto só aceito texto e imagens" (os testes atuais de foto, sticker, voz etc. são adaptados: foto deixa de ser recusada)
- [ ] Testes do handler: `image/png` com nome `print.png`, `image/webp` sem nome, `application/pdf` recusado, vídeo, voz e sticker recusados com o texto novo
