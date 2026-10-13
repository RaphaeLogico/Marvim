# 07: Voz: transcrição, Confirmação, correção por reply e Nota

**What to build:** uma mensagem de voz é baixada, transcrita, interpretada e proposta numa prévia com Confirmar/Descartar, com a correção por resposta (áudio ou texto). Nesta fatia, o único destino gravado é a **Nota** (também a reserva quando a interpretação falha); compras é o ticket 08 e Lembrete é o épico `lembretes-por-voz`. Ver `../spec.md`, "Voz".

**Blocked by:** 01, 04 (armazém de Confirmações)

**Status:** needs-triage

- [ ] `message.Voice` com até 3 min dispara o fluxo; acima, "🎙️ Áudio longo demais (máx. 3 min)" sem baixar; `Audio` e vídeo-nota continuam recusados; a resposta de não suportado vira "Por enquanto só aceito texto, imagens e áudio"
- [ ] Download com `Retentativa`; "digitando…"; transcrição; transcrição vazia ou falha → "❌ Não consegui entender o áudio. Manda outro ou escreve"
- [ ] Validação da `Intencao` numa classe pura (testes com JSON); `acao` desconhecida ou JSON inválido → prévia de 📝 Nota com a transcrição
- [ ] Prévia `🎙️ "…"` + `→ 📝 Nota: …` (com Categorias) e a linha de correção; botões `voz:c:<id>` e `voz:d:<id>`
- [ ] "hashtag finanças" falado vira `#financas` e segue Categorias, Apelidos e Hubs como uma Nota de texto
- [ ] Confirmar grava a Nota com o id e a data da mensagem que originou a Confirmação (detecção de duplicata da Inbox vale); Descartar → "🗑️ Descartado"
- [ ] Correção: voz ou texto respondendo a uma prévia de voz é reconhecido pelos botões da mensagem respondida (confirmar que o `reply_to_message` traz o `reply_markup`; senão, pelo texto); interpretada com a fala anterior; a prévia antiga vira "↩️ Corrigido abaixo"; a Confirmação antiga sai
- [ ] Um texto que responde a uma prévia de voz **não** vira Nota direto (passa pela correção)
- [ ] `acao: lembrete` vira prévia de Nota até o épico `lembretes-por-voz`
- [ ] Sem chave: "Áudio não configurado"
- [ ] Testes do handler com fakes de transcrição e interpretação para cada item acima

## Comments
