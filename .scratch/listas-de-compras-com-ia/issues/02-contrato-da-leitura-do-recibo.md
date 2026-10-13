# 02: Contrato da leitura do Recibo

**What to build:** o JSON Schema que o adapter de visão manda ao provedor e a classe estática pura que transforma o JSON devolvido numa `LeituraDoRecibo` validada, mais o prompt que numera os Itens pendentes. Ver `../spec.md`, "Contrato da leitura".

**Blocked by:** nenhum (pode andar em paralelo com o 01; o adapter do 01 passa a usar esta classe)

**Status:** needs-triage

- [x] Schema com `legivel`, `motivo`, `total_centimos`, `linhas[]` (`no_recibo`, `nome`, `valor_centimos`, `item`); valores em cêntimos inteiros
- [x] O prompt numera os pendentes (`0: arroz`…), pede `item: null` para o que não está na lista e um `nome` curto e legível para os extras
- [x] Índice fora do intervalo vira extra; índices repetidos somam os valores; valor negativo (desconto) entra no total mas não vira Item; linha sem `nome` usa o `no_recibo`
- [x] `total_centimos` nulo: total = soma das linhas, com a marca "calculado"; soma ≠ total: a leitura carrega a divergência para a prévia avisar
- [x] `legivel: false` vira uma leitura ilegível com o `motivo`
- [x] JSON inválido, truncado ou fora do schema lança uma exceção de leitura (a mesma que a falha de rede, para o handler)
- [x] Formatação de valor pt-PT (`2,49 €`, `-0,50 €`, `1234,00 €`, sem separador de milhar, para casar com o regex do ticket 03) definida e testada num lugar só
- [x] Testes diretos com strings JSON cobrindo cada caso acima

## Comments

Concluída: 694 testes passam (49 novos em `ContratoDoReciboTests.cs`, só com strings JSON, sem I/O). Decisões e pontos que valem registro:
- **Peças novas:** `ContratoDoRecibo` (instruções, schema, pedido numerado e `Ler`), `LeituraDoRecibo` com `CompraCasada` e `CompraExtra` (os tipos do domínio que o ticket 01 listava) e `RespostaDaIAInvalidaException`. O ticket 01 só precisa da porta `ILeitorDeRecibos` devolvendo `LeituraDoRecibo`.
- **Tolerante no formato, estrito no dinheiro:** a resposta é lida do primeiro `{` ao último `}` (cerca de markdown e texto em volta não quebram), aceita vírgula sobrando e `249.0`. Já um `valor_centimos` ausente, em texto (`"2,49"`) ou fracionário (`2.5`), uma linha que não é objeto ou um `legivel` ausente lançam `RespostaDaIAInvalidaException` (com a causa na mensagem), que o handler trata como falha da IA e tenta de novo.
- **`item` inválido nunca lança:** fora de `0..n-1`, negativo, texto ou ausente vira extra (na dúvida, extra é mais seguro que casar errado).
- **Descontos (valor negativo):** entram na soma e em `DescontosCentimos`, nunca viram Item e nunca mexem no valor do Item casado, mesmo que a IA aponte um índice. O valor `0` (brinde) é um Item.
- **Total:** ausente, em texto, fracionário ou negativo vira "calculado" pela soma das linhas; se o total veio do Recibo e a soma diverge, `SomaDiverge` fica verdadeiro e a prévia avisa (ticket 04).
- **Ilegível:** `legivel: false` (motivo padrão "sem motivo informado") e também um Recibo "legível" sem nenhum produto (lista vazia ou só descontos), com o motivo "nenhum produto encontrado".
- **Nomes:** espaços e quebras de linha colapsados (uma quebra de linha no nome quebraria a linha do checklist); nome vazio usa o `no_recibo`; os dois vazios é resposta inválida.
- **Limite de valor:** acima de 10 milhões de euros em cêntimos é lixo e invalida a resposta (também evita estouro nas somas).
- **Reaproveitado do 03:** a formatação de valor é a do `Dinheiro`.
- **Não tratado:** o `Schema` segue o subconjunto "strict" dos provedores (todo campo obrigatório, nulos explícitos); se o adapter do ticket 01 usar `GetResponseAsync<T>`, o schema pode vir do tipo C# e este texto fica como referência testada. Um teste garante que o exemplo do contrato e o schema declaram as mesmas propriedades.
