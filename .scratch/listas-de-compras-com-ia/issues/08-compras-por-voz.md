# 08: Compras por voz

**What to build:** quando a interpretação de um áudio é `compras`, a prévia mostra a lista e os Itens, e o Confirmar os anota pelo mesmo caminho do `/compras`. Ver `../spec.md`, "Voz" (Intenção e Confirmar).

**Blocked by:** 07

**Status:** needs-triage

- [ ] Prévia `→ 🛒 Lista da Semana: leite, pão` (ou do Mês quando `lista: mes`)
- [ ] Itens da Intenção passam pelo mesmo `Split`/limpeza do `/compras` (sem vazios, sem marcadores)
- [ ] `acao: compras` sem nenhum Item válido vira prévia de Nota com a transcrição
- [ ] Confirmar chama o `AddAsync` da lista (cria a lista se preciso, regras de duplicata, Painel) e edita a prévia com o texto de sempre ("🛒 Lista da Semana: …", "Já estavam na lista: …")
- [ ] Falha de gravação: toast "❌ Erro ao salvar lista"; a Confirmação continua
- [ ] Correção "não, é pro mês" troca a lista na nova prévia
- [ ] Testes do handler: Semana, Mês, duplicatas, lista nova, correção, falha de gravação

## Comments
