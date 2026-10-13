# 08: Compras por voz

**What to build:** quando a interpretação de um áudio é `compras`, a prévia mostra a lista e os Itens, e o Confirmar os anota pelo mesmo caminho do `/compras`. Ver `../spec.md`, "Voz" (Intenção e Confirmar).

**Blocked by:** 07

**Status:** needs-triage

- [x] Prévia `→ 🛒 Lista da Semana: leite, pão` (ou do Mês quando `lista: mes`)
- [x] Itens da Intenção passam pelo mesmo `Split`/limpeza do `/compras` (sem vazios, sem marcadores)
- [x] `acao: compras` sem nenhum Item válido vira prévia de Nota com a transcrição
- [x] Confirmar chama o `AddAsync` da lista (cria a lista se preciso, regras de duplicata, Painel) e edita a prévia com o texto de sempre ("🛒 Lista da Semana: …", "Já estavam na lista: …")
- [x] Falha de gravação: toast "❌ Erro ao salvar lista"; a Confirmação continua
- [x] Correção "não, é pro mês" troca a lista na nova prévia
- [x] Testes do handler: Semana, Mês, duplicatas, lista nova, correção, falha de gravação

## Comments

Concluída: 1089 testes passam e 2 ficam pulados (eram 1078 e 2 antes do ticket); 11 novos em `TelegramUpdateHandlerTests.VozCompras.cs` (o teste do ticket 07 que dizia "compras viram Nota" passou a valer só para o Lembrete). Decisões e pontos que valem registro:
- **O que mudou:** `EffectiveIntent` deixa passar a ação `compras` quando sobra ao menos um Item; `VozMensagens.AcaoDeCompras` descreve a lista na prévia (`→ 🛒 Lista da Semana: leite, pão`, sem os repetidos); o Confirmar (`AddSpokenShoppingAsync`) chama o `ListaDeComprasStore.AddAsync` do `/compras`, então a criação da lista, as regras de duplicata (pendente não repete, marcado volta), o Painel, a retentativa e a resposta ("🛒 Nova lista da Semana: leite, pão", "Já estavam na lista: …") são exatamente as de lá.
- **Achado no teste e corrigido:** `EffectiveIntent` confiava em `Itens.Count`, e um `Itens` só com textos em branco (o que um adapter malcomportado poderia devolver; o parser do `ContratoDaFala` já os filtra) geraria uma prévia "Lista da Semana: " vazia. Agora o handler passa os Itens de novo pela limpeza do `/compras`; sem nenhum Item válido, a prévia é a de uma Nota com a transcrição.
- **Correção troca o destino:** "não, é pro mês" gera uma nova prévia da lista do Mês, e o Confirmar grava só nela; corrigir de compras para Nota também funciona (a lista nem é criada). Descartar não cria lista.
- **Falha de gravação:** toast "❌ Erro ao salvar lista" (com a lista presa pelo Obsidian), a Confirmação continua, e o segundo toque anota. Toque repetido depois de gravar → "Essa confirmação expirou" e nada é anotado em dobro.
- **Não tratado / validar à mão:** a IA decidir `lista: "mes"` por "pro mês", "do mês" ou "compra grande" é só prompt (a qualidade precisa ser conferida com falas reais); quantidades ditas ("dois litros de leite") entram no texto do Item como a IA as escrever.
