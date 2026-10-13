# 07: Voz: transcrição, Confirmação, correção por reply e Nota

**What to build:** uma mensagem de voz é baixada, transcrita, interpretada e proposta numa prévia com Confirmar/Descartar, com a correção por resposta (áudio ou texto). Nesta fatia, o único destino gravado é a **Nota** (também a reserva quando a interpretação falha); compras é o ticket 08 e Lembrete é o épico `lembretes-por-voz`. Ver `../spec.md`, "Voz".

**Blocked by:** 01, 04 (armazém de Confirmações)

**Status:** needs-triage

- [x] `message.Voice` com até 3 min dispara o fluxo; acima, "🎙️ Áudio longo demais (máx. 3 min)" sem baixar; `Audio` e vídeo-nota continuam recusados; a resposta de não suportado vira "Por enquanto só aceito texto, imagens e áudio"
- [x] Download com `Retentativa`; "digitando…"; transcrição; transcrição vazia ou falha → "❌ Não consegui entender o áudio. Manda outro ou escreve"
- [x] Validação da `Intencao` numa classe pura (testes com JSON); `acao` desconhecida ou JSON inválido → prévia de 📝 Nota com a transcrição
- [x] Prévia `🎙️ "…"` + `→ 📝 Nota: …` (com Categorias) e a linha de correção; botões `voz:c:<id>` e `voz:d:<id>`
- [x] "hashtag finanças" falado vira `#financas` e segue Categorias, Apelidos e Hubs como uma Nota de texto
- [x] Confirmar grava a Nota com o id e a data da mensagem que originou a Confirmação (detecção de duplicata da Inbox vale); Descartar → "🗑️ Descartado"
- [x] Correção: voz ou texto respondendo a uma prévia de voz é reconhecido pelos botões da mensagem respondida (confirmar que o `reply_to_message` traz o `reply_markup`; senão, pelo texto); interpretada com a fala anterior; a prévia antiga vira "↩️ Corrigido abaixo"; a Confirmação antiga sai
- [x] Um texto que responde a uma prévia de voz **não** vira Nota direto (passa pela correção)
- [x] `acao: lembrete` vira prévia de Nota até o épico `lembretes-por-voz`
- [x] Sem chave: "Áudio não configurado"
- [x] Testes do handler com fakes de transcrição e interpretação para cada item acima

## Comments

Concluída: 1078 testes passam e 2 ficam pulados (eram 948 e 2 antes do ticket: 130 novos): `ContratoDaFalaTests` 53, `VozMensagensTests` 35, `TelegramUpdateHandlerTests.Voz.cs` 35, o adapter de interpretação 4 (3 com cliente MEAI falso e 1 contra o SDK real com servidor falso) e o worker 2, mais 1 caso a mais nos testes de conteúdo não suportado (a voz saiu da lista; entraram o áudio-arquivo e o vídeo-nota). Decisões e pontos que valem registro:
- **Peças novas:** `ContratoDaFala` (instruções, schema, pedido e `Ler`), `InterpretacaoDeFalaMeai` (o adapter que o ticket 01 deixou para cá, já registrado no `AddIA` e testado contra o SDK real com servidor HTTP falso), `JsonDaIA` (o parse tolerante de JSON que o `ContratoDoRecibo` e o da fala compartilham), `VozMensagens` (textos, prévia, botões `voz:c|d:<id>` e a leitura da prévia de volta), `ConfirmacaoDeVoz`, `EdicaoDeOutraMensagem` na `Resposta` (com o worker aplicando-a) e `TelegramUpdateHandler.Voz.cs`. O helper `CallAiWithRetriesAsync` (3 tentativas, "digitando…" a cada uma, IA sem chave sem repetir, desligamento vira cancelamento) agora serve ao Recibo e à voz.
- **A pergunta do `reply_markup` ficou resolvida pelo desenho:** o handler não depende de o Telegram devolver os botões dentro de `reply_to_message`. A primeira linha da prévia é `🎙️ "<transcrição>"` e a correção a lê de volta dali; é por isso que ela funciona sem estado, até depois de um reinício. Se os botões vierem junto (`voz:c:<id>`), o id da Confirmação antiga também é lido e ela é descartada; se não, ela só expira sozinha, e o "Corrigido abaixo" tira os botões da prévia antiga de qualquer jeito.
- **Correções encadeadas:** a nova prévia mostra a conversa toda, `🎙️ "compra leite ➜ é pro mês"`, e a próxima correção recebe essa cadeia como "fala anterior" (a IA é instruída: vale a última). A cadeia guarda o fim quando passa de 1500 caracteres. Se a interpretação de uma correção falha, a Nota guarda a conversa toda como texto corrido, sem as setas.
- **Edição da prévia antiga:** uma `Resposta` nova (`EdicaoDeOutra`) que o worker aplica antes dos envios, para "↩️ Corrigido abaixo" aparecer antes da prévia nova. É de melhor esforço: se o Telegram recusar a edição, só vai para o log (testado), e a prévia nova sai igual.
- **Transcrição e falhas:** download com as 3 tentativas de sempre; transcrição repetida 3×; falha ou texto vazio → "❌ Não consegui entender o áudio. Manda outro ou escreve"; sem chave → "Áudio não configurado" (sem repetir). Duração acima de 180 s → recusado antes de baixar (exatamente 180 passa), e arquivo acima de 20 MB também. Áudio como arquivo e vídeo-nota continuam recusados, com o texto "Por enquanto só aceito texto, imagens e mensagens de voz".
- **Interpretação que falha:** depois de 3 tentativas (ou sem chave), a prévia propõe guardar a transcrição como Nota, com o aviso "⚠️ Não consegui interpretar; proponho guardar como Nota." Nada se perde, e o usuário ainda pode corrigir.
- **Destinos nesta fatia:** só a Nota é gravada. `compras` e `lembrete` viram, por enquanto, a prévia de uma Nota com o que foi dito (`EffectiveIntent` é o ponto único que os tickets 08 e do épico de Lembretes vão abrir). A Nota usa o id e a data da mensagem de voz, então uma voz reprocessada depois de uma queda não duplica; a gravação passa pela mesma `Retentativa` das Notas e, se falhar, a Confirmação continua.
- **Hashtag falada:** só o prompt converte "hashtag finanças" em `#financas`; depois disso, Categorias, Apelidos e Hubs seguem as regras normais de uma Nota (testado com `#trabalho`). A qualidade dessa conversão pela IA precisa ser validada à mão.
- **Limites conhecidos / validar à mão:** (1) a correção depende de o usuário responder (reply) à prévia; sem reply, a mensagem nova é uma voz ou uma Nota nova. (2) A transcrição e a interpretação reais só foram exercitadas contra servidores falsos: mande uma mensagem de voz de verdade e confira a prévia, a correção por reply e o Confirmar. (3) O texto da prévia nunca passa de ~2000 caracteres (a transcrição é cortada em 1500 e a Nota em 400).
