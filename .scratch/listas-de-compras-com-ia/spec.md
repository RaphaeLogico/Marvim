# Épico: Lista de Compras com IA (Recibos e voz)

Status: needs-triage

Épico irmão: `../lembretes-por-voz/spec.md` (depende da fundação e da voz deste épico).

## Problem Statement

Depois da compra, marcar Item por Item no Telegram é tedioso, e o valor gasto se perde: fica só no papel do cupom. Além disso, anotar Itens exige digitar, e no carro ou com as mãos ocupadas é mais fácil falar. Quero fotografar o cupom e ver a Lista de Compras se atualizar sozinha com o que comprei, quanto paguei e o que ficou faltando. Também quero mandar um áudio dizendo o que falta comprar, com a chance de conferir antes de gravar.

## Solution

**Recibo.** Uma foto com a legenda `/recibo` (ou `/recibo /mes`) vira um **Recibo**: a imagem é guardada como Anexo, e uma LLM com visão faz a **Conciliação** com os Itens pendentes da Lista de Compras ativa. O bot mostra uma prévia (comprados com o valor, extras fora da lista, o que faltou e o total) com os botões Confirmar, Trocar de lista e Descartar. Só o Confirmar grava: os Itens casados ficam `- [x] arroz · 2,49 €`, os extras entram já marcados, e a lista ganha um bloco `## Recibos` com a imagem e o total. Se não sobrar nenhum Item pendente, a lista é concluída sozinha.

**Voz.** Uma mensagem de voz é transcrita e interpretada por uma LLM como compras, Lembrete ou Nota. O bot mostra a transcrição e a ação entendida, com Confirmar e Descartar; para corrigir, o usuário responde à mensagem com outro áudio ou texto. Este épico entrega a voz com os destinos **compras** e **Nota**. O destino **Lembrete** é do épico `lembretes-por-voz`.

Toda ação proposta por IA é uma **Confirmação** em memória (ADR 0003). O acesso às LLMs fica atrás de portas do domínio (ADR 0002).

## User Stories

1. Como usuário, quero mandar a foto do cupom com a legenda `/recibo`, para conciliar com a lista da Semana sem marcar nada à mão.
2. Como usuário, quero `/recibo /mes` para conciliar com a lista do Mês.
3. Como usuário, quero mandar `/recibo` sem foto e o bot me pedir a foto, como nos outros comandos guiados.
4. Como usuário, quero ver uma prévia da Conciliação antes de gravar, para conferir o que a IA entendeu.
5. Como usuário, quero trocar a lista da prévia (Semana ↔ Mês) com um toque, se escolhi errado.
6. Como usuário, quero descartar a prévia sem deixar nada gravado nem imagem sobrando.
7. Como usuário, quero que os Itens comprados fiquem marcados com o valor pago (`- [x] arroz · 2,49 €`).
8. Como usuário, quero que o que comprei e não estava na lista entre como Item extra já marcado, com um nome legível e o valor.
9. Como usuário, quero que o que faltou continue pendente e apareça destacado na resposta.
10. Como usuário, quero a imagem do Recibo e o total no fim da lista, no Obsidian.
11. Como usuário, quero vários Recibos na mesma lista (duas lojas).
12. Como usuário, quero que a lista seja concluída sozinha quando o Recibo marcar tudo o que faltava.
13. Como usuário, quero um aviso claro quando a foto estiver ilegível ou a IA estiver fora do ar, para mandar de novo.
14. Como usuário, quero que os botões e a busca de Itens continuem funcionando com o valor na linha (o valor não muda a identidade do Item).
15. Como usuário, quero mandar um áudio "compra leite e pão" e, depois de confirmar, ver os Itens na lista da Semana ("…pro mês" vai para a do Mês).
16. Como usuário, quero ver a transcrição e a ação antes de gravar, e poder corrigir respondendo com outro áudio ou texto.
17. Como usuário, quero que um áudio que é só um pensamento vire uma Nota na Inbox (com Categorias se eu disser "hashtag finanças").
18. Como usuário, quero que o Marvim funcione normalmente sem a chave da IA configurada, só sem essas features.

## Implementation Decisions

### Fundação (compartilhada com `lembretes-por-voz`)

- **Portas** (ADR 0002), em português e nomeadas pelo que o domínio precisa:
  - `ILeitorDeRecibos.LerAsync(Stream imagem, string mimeType, IReadOnlyList<string> pendentes, CancellationToken) → LeituraDoRecibo`
  - `ITranscricaoDeAudio.TranscreverAsync(Stream audio, string mimeType, CancellationToken) → string`
  - `IInterpretacaoDeFala.InterpretarAsync(string fala, string? falaAnterior, DateTimeOffset agoraEmLisboa, CancellationToken) → Intencao`

  Elas lançam uma exceção em falha de rede, timeout ou JSON inválido, que o handler trata.
- **Adapters:** Microsoft.Extensions.AI (`IChatClient` com `GetResponseAsync<T>` e JSON Schema; `ISpeechToTextClient`), provedor OpenAI. O `HttpClient` é dedicado, com timeout de 60 s. O prompt da visão numera os Itens pendentes (`0: arroz`, `1: leite`…) e pede os valores em cêntimos. O áudio do Telegram (`audio/ogg`, Opus) vai direto, sem conversão.
- **Configuração:** `OPENAI_API_KEY` (ou `LLM_API_KEY`), `LLM_MODELO_VISAO`, `LLM_MODELO_TEXTO` e `LLM_MODELO_TRANSCRICAO` (com padrões por provedor em `LlmOptions.ComPadroes()`), mapeados em `Program.cs` como os outros. Tudo é opcional: o `StartupConfigurationCheck` só valida os modelos se a chave existir. Sem chave, as portas são implementações "não configurado", e `/recibo` responde "Leitura de recibos não configurada" e a voz "Áudio não configurado".
- **Confirmações** (ADR 0003): um armazém singleton em memória, chaveado pelo id da mensagem do usuário que originou a Confirmação, com expiração de 24 h pelo `TimeProvider`. Ela sai no Confirmar bem-sucedido ou no Descartar; se a gravação falhar, fica e pode ser confirmada de novo. Um botão sem Confirmação responde com o toast "Essa confirmação expirou".
- **Espera:** antes de chamar uma porta de IA, o handler pede o "digitando…" ao Telegram por uma porta pequena (no-op nos testes). Os updates continuam sendo processados um por vez; o bloqueio de até ~60 s é aceito (um usuário só).

### Recibo

- **Gatilho:** foto (ou imagem enviada como arquivo) cuja legenda, sem espaços nas pontas, é `/recibo` ou `/recibo /mes` (também `/mês`, sem diferenciar maiúsculas, como no `/compras`). Qualquer outra legenda continua virando Nota, como hoje. `/recibo` em texto puro pergunta pela foto com resposta forçada ("🧾 Manda a foto do recibo", com a lista no texto da pergunta, para que a resposta saiba o tipo), no padrão dos `PerguntasGuiadas`; uma foto respondendo a essa pergunta é um Recibo. Um álbum com `/recibo` responde "Manda um Recibo por vez" e nada é gravado. Os limites de 20 MB e o download com `Retentativa` são os das imagens.
- **Sem lista ativa do tipo:** responde "Não há lista da Semana ativa" (ou do Mês), sem chamar a LLM e sem gravar o Anexo.
- **Anexo:** é gravado antes da leitura, em `Anexos/Recibo yyyy-MM-dd.jpg` (data de Lisboa; ` (2)`… em colisão), pelo `AnexoStore`. Ele é apagado no Descartar, na leitura ilegível e na falha da LLM. Se a Confirmação expirar, o Anexo fica órfão.
- **Contrato da leitura** (JSON Schema enviado ao provedor; validado de novo no C# por uma classe estática pura):
  ```json
  {
    "legivel": true,
    "motivo": null,
    "total_centimos": 877,
    "linhas": [
      { "no_recibo": "ARROZ AGULHA 1KG", "nome": "arroz", "valor_centimos": 249, "item": 0 },
      { "no_recibo": "CHOC LEITE 100G", "nome": "chocolate", "valor_centimos": 129, "item": null }
    ]
  }
  ```
  - `item` é o índice do Item pendente enviado, ou `null` para um extra.
  - Validação: um índice fora do intervalo vira extra. Duas linhas com o mesmo índice somam os valores. Linhas com valor negativo (descontos) entram na soma, mas não viram Item. Uma linha sem `nome` usa o `no_recibo`.
  - Se `total_centimos` vier nulo, o total é a soma das linhas, com o aviso "(total calculado)". Se a soma não bater com o total, a prévia avisa "⚠️ A soma das linhas (X) não bate com o total (Y)", sem falhar.
  - JSON que não passa no schema conta como falha da LLM.
- **Prévia** (não grava nada na lista):
  ```
  🧾 Recibo · Lista da Semana
  Comprados: arroz 2,49 €, leite 0,89 €, café 4,10 €
  Fora da lista: chocolate 1,29 €
  Faltaram: azeite, sal
  Total: 8,77 €
  ```
  As partes vazias são omitidas. Os botões são `✅ Confirmar` (`rec:c:<msgId>`), `🔄 Lista do Mês` / `🔄 Lista da Semana` (`rec:t:<msgId>`) e `❌ Descartar` (`rec:d:<msgId>`). Trocar lê de novo com os pendentes da outra lista (mais uma chamada à LLM) e edita a mensagem; sem lista ativa do outro tipo, o toast é "Não há lista do Mês ativa".
- **Valores:** em euros, formato pt-PT: `2,49 €` (vírgula decimal e o símbolo depois).
- **Confirmar grava a Conciliação** numa única reescrita atômica da lista (`VaultFiles.ReplaceAtomicallyAsync`, `Retentativa`):
  - **Casados:** cada Item é achado pelo hash do texto, como nos botões (a lista pode ter mudado desde a prévia). Ele fica `- [x] arroz · 2,49 €`; se já estava marcado, só ganha o valor. Se ele sumiu da lista, entra como extra.
  - **Extras:** entram como `- [x] chocolate · 1,29 €`, mesmo que já exista um Item marcado com o mesmo nome (de outro Recibo), porque são o registro da compra.
  - **Bloco no fim do arquivo** (criado no primeiro Recibo; os seguintes acrescentam abaixo):
    ```
    ## Recibos

    ### 13/10/2026 19:42 · 8,77 €
    ![[Anexos/Recibo 2026-10-13.jpg]]
    ```
  - **Itens novos depois do bloco:** um Item novo (adição, extra ou `Passar`) entra logo antes de `## Recibos`, se existir; senão no fim, como hoje.
  - **Resposta:** a mensagem da prévia é editada para "✅ Recibo conciliado: 3 comprados, 1 fora da lista, faltaram azeite e sal · 8,77 €", sem botões. O Painel é refeito.
  - **Falha de gravação:** toast "❌ Erro ao salvar lista"; a Confirmação continua.
- **Conclusão automática:** se, depois do Confirmar, a lista não tem nenhum Item pendente, ela é concluída pelo mesmo caminho do `/feito` sem pendentes (`status: concluida`, `concluida_em`, ` ✅` no nome, Painel), e a edição acrescenta "· Lista da Semana concluída". Marcar o último Item pelo botão **não** conclui.
- **Valor no Item** (`ChecklistDeCompras`): o sufixo ` · <valor> €` no fim da linha (regex estrito: `\s·\s-?\d+,\d{2}\s€$`) é separado do texto. `Normalize`, `HashOf`, as duplicatas da adição e o Painel usam só o texto. Os botões da lista mostram `✅ arroz · 2,49 €`. Desmarcar um Item pelo botão mantém o valor. Um Item marcado com valor que volta pela adição (`/compras arroz`) volta sem o valor, porque é uma compra nova (o valor antigo continua no bloco `## Recibos`).
- **Falhas:**
  - `legivel: false`: "📷 Não consegui ler o recibo (<motivo>). Manda outra foto". O Anexo é apagado.
  - Falha da LLM (rede, timeout, JSON inválido) depois de 3 tentativas com `Retentativa`: "❌ Não consegui ler o recibo agora, tenta de novo daqui a pouco". O Anexo é apagado.
  - Não há botão de "tentar de novo".
  - `OperationCanceledException` segue a regra de sempre: o Anexo é apagado e a mensagem volta na próxima partida, gerando uma nova prévia.
- **Descoberta:** `MenuDeComandosWorker` registra `recibo` ("Conciliar um recibo com a lista de compras"), e o `/start` cita o `/recibo`.

### Voz (base; destinos compras e Nota)

- **Gatilho:** `message.Voice`. Áudio enviado como arquivo (`Audio`) e vídeo-nota continuam recusados. Um áudio com mais de 3 minutos (`Voice.Duration`) responde "🎙️ Áudio longo demais (máx. 3 min)" sem baixar. O texto de conteúdo não suportado passa a ser "Por enquanto só aceito texto, imagens e áudio".
- **Fluxo:** baixar (`IArquivosDoTelegram`, `Retentativa`) → transcrever → interpretar → Confirmação. O áudio não é guardado no Vault.
- **Intenção** (saída estruturada da `IInterpretacaoDeFala`, validada no C#):
  ```json
  { "acao": "compras", "itens": ["leite", "pão"], "lista": "semana",
    "texto": null, "quando": null, "periodo": null }
  ```
  - `acao` é `compras | lembrete | nota`.
  - Para `nota`, `texto` é a transcrição, com "hashtag X" falado convertido em `#x`. A LLM não inventa Categorias.
  - Para `compras`, `lista` é `semana` (padrão) ou `mes`, e os Itens vêm curtos.
  - `quando` e `periodo` são do épico `lembretes-por-voz`; até ele existir, um `lembrete` é proposto como Nota.
  - Um áudio é uma ação: se o usuário misturar, a LLM escolhe a principal.
- **Prévia:**
  ```
  🎙️ "compra leite e pão pra semana"
  → 🛒 Lista da Semana: leite, pão
  Responda a esta mensagem com outro áudio ou texto para corrigir.
  ```
  Os botões são `✅ Confirmar` (`voz:c:<msgId>`) e `❌ Descartar` (`voz:d:<msgId>`). Para Nota, a seta mostra "→ 📝 Nota" com o texto e as Categorias.
- **Correção:** uma mensagem (voz ou texto) que **responde** a uma prévia de voz do bot é reconhecida pelo `callback_data` dos botões da mensagem respondida. Isso não precisa de estado extra; o implementador deve confirmar que o `reply_to_message` traz o `reply_markup`, e senão usar o texto. A nova fala é interpretada com a transcrição anterior como contexto (`falaAnterior`). A Confirmação anterior é substituída pela nova, chaveada pela mensagem da correção, e a prévia antiga é editada para "↩️ Corrigido abaixo", sem botões.
- **Confirmar:**
  - **compras:** usa o `AddAsync` do `/compras`, com as mesmas regras de duplicata e o mesmo texto de resposta, editando a prévia.
  - **Nota:** usa o `NotaComposer`/`InboxStore` com o id e a data da mensagem que originou a Confirmação; a resposta é a de uma Nota criada.
- **Descartar:** edita a prévia para "🗑️ Descartado".
- **Falhas:**
  - Transcrição que falha (depois de 3 tentativas) ou vem vazia: "❌ Não consegui entender o áudio. Manda outro ou escreve".
  - Interpretação que falha com a transcrição boa: a prévia propõe 📝 Nota com a transcrição.
  - Uma mensagem de voz reprocessada depois de uma queda gera uma nova prévia (nada foi gravado).

### Fora do escopo

Reconciliação sem `/recibo` (classificar toda foto), mais de um Recibo por mensagem, um "tentar de novo" para a LLM, guardar o áudio, várias ações num áudio, outros provedores além da OpenAI, moedas além do euro, totais por lista no Painel de Compras.

## Testing Decisions

- **O que é um bom teste:** o comportamento externo do handler. Dado um `Update` (foto com legenda, voz, callback, resposta), qual `Resposta` volta e quais arquivos ficam em `Compras/` e `Anexos/`, com o conteúdo exato. Sem chamada externa: as portas de IA são fakes que devolvem uma `LeituraDoRecibo`/`Intencao` pronta ou lançam exceção.
- **Contratos puros:** a validação do JSON do Recibo e da Intenção é testada direto com strings JSON (válido, total nulo, índice fora do intervalo, índice repetido, desconto negativo, campos faltando, truncado). O sufixo de valor do `ChecklistDeCompras` também é testado direto (parse, `Normalize`/`HashOf` iguais com e sem valor, formato pt-PT).
- **Handler:** com Vault temporário real, `FakeTimeProvider` e `FakeArquivos`.
  - Prévia (casados, extras, faltaram, aviso de soma) e cada botão (Confirmar, Trocar, Descartar, toque repetido, expirado).
  - Arquivo exato depois de Confirmar (linhas marcadas com valor, extras, bloco `## Recibos`, CRLF preservado, Item novo inserido antes do bloco).
  - Conclusão automática e lista sem lista ativa.
  - Ilegível, falha da LLM, cancelamento e Anexo apagado.
  - Voz: compras, Nota, Hashtag falada, correção por reply, duração longa, falha de transcrição, falha da interpretação virando Nota, sem chave configurada.
- **Fora dos testes automatizados:** os adapters MEAI/OpenAI (no máximo um teste `Explicit` com chave real), a qualidade da leitura e do roteamento, e a aparência no Obsidian. Validados à mão com cupons reais.
- **Prior art:** `TelegramUpdateHandlerTests.Compras*.cs`, `TelegramUpdateHandlerTests.Imagens*.cs` e `TelegramUpdateHandlerTests.ComandosGuiados*.cs`.

## Further Notes

- Vocabulário conforme `GLOSSARY.md`: **Recibo**, **Conciliação**, **Confirmação**, **Anexo** (agora também na Lista de Compras), **Lista de Compras**, **Item**, **Nota**.
- ADRs: `docs/adr/0002-llm-por-microsoft-extensions-ai.md` e `docs/adr/0003-confirmacoes-em-memoria.md`.
- O pedido original falava em `assets/`. Ficou `Anexos/`, onde o Vault já guarda as imagens.

## Como ficou a implementação

Os tickets 01 a 08 estão concluídos (ver o comentário de cada um para o detalhe e os testes). O que difere do desenho acima:

- **A foto do Recibo só vai para `Anexos/` depois de lida com sucesso** (a spec dizia "antes da leitura"). Ela é baixada para a memória; qualquer falha (sem chave, ilegível, IA fora do ar, lista inexistente) não deixa nada no Vault.
- **A Conciliação acha os Itens pelo texto normalizado**, não pelo hash de 8 caracteres (o mesmo critério, sem colisão). O Confirmar só grava se a lista ativa tem o mesmo `criada_em` da lista que o Recibo viu; senão, toast "Essa lista já foi concluída".
- **A prévia do Recibo** ganhou "Descontos: …" e "(total calculado)" quando se aplicam, e corta listas longas em "e mais N".
- **A correção de uma voz não depende do `reply_markup` da mensagem respondida**: a primeira linha da prévia (`🎙️ "<transcrição>"`) carrega a fala, então ela funciona sem estado, até depois de um reinício. As correções se encadeiam com ` ➜ ` e a IA recebe a conversa toda. Para editar a prévia antiga, a `Resposta` ganhou `EdicaoDeOutra`.
- **`IInterpretacaoDeFala` tem o seu adapter no ticket 07**, junto com o contrato dele (`ContratoDaFala`); a fundação (ticket 01) trouxe só as portas e os adapters do Recibo e da transcrição.
- **O áudio vai por um arquivo temporário `.ogg`** para a transcrição: sem isso o adaptador da OpenAI rotula qualquer stream como `audio.mp3` (há um teste de caracterização).
- **O provedor é o Gemini** (ver a emenda do ADR 0002): `LLM_API_KEY`, `LLM_PROVEDOR` (`gemini` ou `openai`) e os modelos padrão por provedor (`gemini-2.5-flash` para as três tarefas; `gpt-4o`, `gpt-4o-mini` e `whisper-1` na OpenAI), trocáveis por `LLM_MODELO_*` no `.env`.
- **Validação com a API de verdade** ainda não foi feita: os adapters foram testados contra clientes e um servidor HTTP falsos. `AdaptersComIARealTests` (`MARVIM_TESTES_COM_IA=1`) existe para isso.

