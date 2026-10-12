# 03: Concluir a lista

**What to build:** `/compras /feito` (ou só `/feito`) conclui a lista da Semana e `/compras /mes /feito` a do Mês. Com Itens pendentes, o bot pergunta se eles passam para a próxima lista (`Passar`/`Deixar`). O Painel passa a mostrar o Histórico. Ver `../spec.md`, "Concluir" e "Painel de Compras".

**Blocked by:** 01

**Status:** ready-for-agent

- [ ] `/compras /feito` muda a lista ativa da Semana para `status: concluida` e acrescenta `concluida_em` (Lisboa, pelo `TimeProvider`) antes do `---` final, de forma atômica, preservando o resto do arquivo
- [ ] `/feito` e `/feito@bot` sozinhos valem como `/compras /feito`; `/compras /mes /feito` conclui a do Mês; `/compras /feito arroz` responde o texto de uso
- [ ] Sem pendentes: "✅ Lista da Semana concluída (N comprados)"
- [ ] Com pendentes: "✅ Lista da Semana concluída. Ficaram N pendentes: a, b, c. Passo para a próxima lista da Semana?" com os botões `Passar` (`cmp:p:<lista>`) e `Deixar` (`cmp:d:<lista>`), com `<lista>` no formato dos botões de Item (`s` ou `m` + `criada_em` em segundos Unix, como em `cmp:t:s1791466325:0:b4441a9b`); a lista já fica concluída
- [ ] `Passar` acrescenta os pendentes à lista ativa do tipo no momento do toque (criando-a se preciso), com as regras de duplicata da adição, e edita a mensagem para "… N pendentes passaram para a lista da Semana", sem botões; os Itens continuam `- [ ]` na lista concluída
- [ ] `Deixar` edita a mensagem para "… os pendentes ficaram na lista concluída", sem botões
- [ ] Um `Passar` tocado de novo não duplica Itens
- [ ] Sem lista ativa: "Não há lista da Semana ativa" e nada muda
- [ ] Depois de concluir, a próxima adição cria uma lista nova; no mesmo dia, com o sufixo ` (2)`
- [ ] O Painel mostra o Histórico, do `concluida_em` mais recente para o mais antigo, com "(concluída em dd/MM/yyyy)"
- [ ] Testes do handler cobrindo os itens acima
