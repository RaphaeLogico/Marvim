# 06: Falhas do Recibo e descoberta do `/recibo`

**What to build:** os caminhos de erro do Recibo (ilegível, LLM fora do ar, cancelamento) sempre limpam o Anexo e dão um aviso claro; e o `/recibo` aparece no menu "/" e no `/start`. Ver `../spec.md`, "Falhas" e "Descoberta" em "Recibo".

**Blocked by:** 04

**Status:** needs-triage

- [x] `legivel: false`: "📷 Não consegui ler o recibo (<motivo>). Manda outra foto"; a foto nem chega ao Vault; nenhuma Confirmação
- [x] Falha da LLM (exceção de rede, timeout ou JSON inválido) tentada 3× com `Retentativa`; depois "❌ Não consegui ler o recibo agora, tenta de novo daqui a pouco" e a foto nem chega ao Vault
- [x] A mesma regra vale para o Trocar (toast em vez de mensagem; a prévia anterior continua válida)
- [x] `OperationCanceledException` no download ou na leitura: nada no Vault e exceção propagada (a mensagem volta na próxima partida)
- [x] Download acima de 20 MB e `ArquivoGrandeDemaisException` com as mesmas respostas das imagens
- [x] `MenuDeComandosWorker` registra `recibo` ("Conciliar um recibo com a lista de compras"); `/start` cita `/recibo`
- [x] Testes do handler para cada falha, verificando que `Anexos/` termina vazio; teste do menu

## Comments

Concluída: 895 testes passam e 2 ficam pulados; 16 novos (`TelegramUpdateHandlerTests.RecibosFalhas.cs`), mais o menu e o `/start` atualizados nos testes antigos. Decisões e pontos que valem registro:
- **Parte já feita no ticket 04** (a prévia dependia delas): `legivel: false`, a IA sem chave, o download que falha 3× e a recusa por tamanho. Este ticket acrescentou os testes que faltavam (o `ArquivoGrandeDemaisException` do Telegram não é repetido) e o resto.
- **Retentativa da leitura (`ReadReceiptAsync`):** 3 tentativas com o intervalo de sempre. Rede, timeout (`TaskCanceledException` sem o bot estar sendo desligado) e `RespostaDaIAInvalidaException` são repetidos; depois da terceira, "❌ Não consegui ler o recibo agora, tenta de novo daqui a pouco" e o erro vai para o log. A IA sem chave e o Recibo ilegível **não** são repetidos (testado: uma chamada só). O "digitando…" se repete a cada tentativa, porque o Telegram o apaga em ~5 s.
- **Desligamento:** se o token de cancelamento do bot dispara, qualquer falha vira `OperationCanceledException` (sem retentativa); o worker não avança o offset e a foto volta na próxima partida, gerando uma prévia nova. Vale para o download, a leitura e a troca de lista. A Confirmação de uma troca interrompida continua intacta.
- **Nada para apagar:** como a foto só é gravada depois de uma leitura bem-sucedida (ticket 04), as falhas não deixam `Anexos/` sujo, e todos os testes de falha conferem `Anexos/` vazio e que nenhuma Confirmação ficou. Por isso as linhas do ticket sobre "Anexo apagado" viraram "a foto nem chega ao Vault".
- **Trocar com a IA falhando:** o mesmo texto vai num toast, a prévia anterior continua válida e a foto continua em `Anexos/`.
- **Descoberta:** `/recibo` no menu "/" ("Conciliar um recibo com a lista de compras") e o `/start` agora diz "…e a foto de um recibo com a legenda /recibo para conciliar a compra".
- **Não tratado / validar à mão:** o texto de falha não diz a causa (rede, chave inválida, cota). Ela está no log (`LogError` com a exceção). Chave inválida ou sem crédito na OpenAI também aparece como "agora não deu"; se isso incomodar na prática, vale um ticket para distinguir 401/429 e avisar o usuário.
