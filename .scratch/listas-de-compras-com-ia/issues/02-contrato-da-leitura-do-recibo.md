# 02: Contrato da leitura do Recibo

**What to build:** o JSON Schema que o adapter de visão manda ao provedor e a classe estática pura que transforma o JSON devolvido numa `LeituraDoRecibo` validada, mais o prompt que numera os Itens pendentes. Ver `../spec.md`, "Contrato da leitura".

**Blocked by:** nenhum (pode andar em paralelo com o 01; o adapter do 01 passa a usar esta classe)

**Status:** needs-triage

- [ ] Schema com `legivel`, `motivo`, `total_centimos`, `linhas[]` (`no_recibo`, `nome`, `valor_centimos`, `item`); valores em cêntimos inteiros
- [ ] O prompt numera os pendentes (`0: arroz`…), pede `item: null` para o que não está na lista e um `nome` curto e legível para os extras
- [ ] Índice fora do intervalo vira extra; índices repetidos somam os valores; valor negativo (desconto) entra no total mas não vira Item; linha sem `nome` usa o `no_recibo`
- [ ] `total_centimos` nulo: total = soma das linhas, com a marca "calculado"; soma ≠ total: a leitura carrega a divergência para a prévia avisar
- [ ] `legivel: false` vira uma leitura ilegível com o `motivo`
- [ ] JSON inválido, truncado ou fora do schema lança uma exceção de leitura (a mesma que a falha de rede, para o handler)
- [ ] Formatação de valor pt-PT (`2,49 €`, `-0,50 €`, `1234,00 €`, sem separador de milhar, para casar com o regex do ticket 03) definida e testada num lugar só
- [ ] Testes diretos com strings JSON cobrindo cada caso acima

## Comments
