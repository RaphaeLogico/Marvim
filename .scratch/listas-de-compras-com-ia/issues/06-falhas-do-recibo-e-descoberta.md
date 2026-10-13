# 06: Falhas do Recibo e descoberta do `/recibo`

**What to build:** os caminhos de erro do Recibo (ilegível, LLM fora do ar, cancelamento) sempre limpam o Anexo e dão um aviso claro; e o `/recibo` aparece no menu "/" e no `/start`. Ver `../spec.md`, "Falhas" e "Descoberta" em "Recibo".

**Blocked by:** 04

**Status:** needs-triage

- [ ] `legivel: false`: "📷 Não consegui ler o recibo (<motivo>). Manda outra foto"; Anexo apagado; nenhuma Confirmação
- [ ] Falha da LLM (exceção de rede, timeout ou JSON inválido) tentada 3× com `Retentativa`; depois "❌ Não consegui ler o recibo agora, tenta de novo daqui a pouco" e Anexo apagado
- [ ] A mesma regra vale para o Trocar (toast em vez de mensagem; a prévia anterior continua válida)
- [ ] `OperationCanceledException` no download ou na leitura: Anexo apagado e exceção propagada (a mensagem volta na próxima partida)
- [ ] Download acima de 20 MB e `ArquivoGrandeDemaisException` com as mesmas respostas das imagens
- [ ] `MenuDeComandosWorker` registra `recibo` ("Conciliar um recibo com a lista de compras"); `/start` cita `/recibo`
- [ ] Testes do handler para cada falha, verificando que `Anexos/` termina vazio; teste do menu

## Comments
