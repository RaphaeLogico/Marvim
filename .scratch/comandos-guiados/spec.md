# Spec: Comandos guiados (comando vazio pergunta o que falta)

Status: ready-for-agent

## Problem Statement

No celular, tocar num comando do menu "/" do Telegram envia o comando na hora, vazio: o app não deixa completar a mensagem. Hoje isso dá um resultado ruim para os comandos que precisam de texto. `/lembrete` vazio responde só "Use /lembrete <texto>" e eu tenho que digitar o comando inteiro à mão. `/compras` vazio mostra as listas, mas não oferece nenhum jeito de anotar um Item sem digitar `/compras arroz`. O menu existe justamente para eu não digitar comandos, mas na prática eu volto a digitá-los.

## Solution

Quando um comando chega sem o texto que ele precisa, o bot pergunta o que falta e usa a resposta como se o texto tivesse vindo no comando.

- `/lembrete` vazio responde "⏰ O que devo lembrar?", com a resposta forçada (`ForceReply`: o Telegram abre o campo de texto já como resposta a essa mensagem). O que eu escrever vira o texto do Lembrete e segue o fluxo de sempre, com os botões de horário.
- `/compras` vazio continua mostrando as listas, e cada mensagem de lista ganha um botão **➕ Adicionar**. Tocar nele pergunta "O que anoto na lista da Semana?" (ou "do Mês?"), também com resposta forçada. O que eu escrever é anotado na lista, com as mesmas regras de `/compras <itens>`.

O bot não guarda estado: ele reconhece a resposta pela mensagem do próprio bot a que ela responde (o texto da pergunta), então funciona mesmo se o bot reiniciar entre a pergunta e a resposta.

## User Stories

1. Como usuário, quero tocar em `/lembrete` no menu e ser perguntado "O que devo lembrar?", para não precisar digitar o comando inteiro no celular.
2. Como usuário, quero que o que eu responder à pergunta vire o Lembrete, com os mesmos botões de horário (e o seletor, se houver Mini App), como se eu tivesse mandado `/lembrete <texto>`.
3. Como usuário, quero um botão "➕ Adicionar" em cada lista de compras que o `/compras` mostra, para anotar Itens sem digitar comandos.
4. Como usuário, quero que a pergunta diga em qual lista vou anotar ("da Semana" ou "do Mês"), para eu não errar de lista.
5. Como usuário, quero que a resposta à pergunta de compras aceite vários Itens (vírgula ou linhas) e responda como o `/compras <itens>` responde ("🛒 Lista da Semana: …").
6. Como usuário, quero poder usar o botão "➕ Adicionar" mesmo quando ainda não há lista ativa, para começar uma lista só com toques.
7. Como usuário, quero que o botão continue lá depois de eu marcar ou desmarcar um Item, para anotar o próximo Item em seguida.
8. Como usuário, quero que ignorar a pergunta não custe nada: uma mensagem nova, que não seja resposta à pergunta, continua virando Nota como sempre.
9. Como usuário, quero que, se eu responder à pergunta com um comando (`/feito`, por exemplo), o comando seja executado, e não anotado como texto.
10. Como usuário, quero que a pergunta funcione mesmo se o bot tiver reiniciado depois de ela ser enviada.

## Implementation Decisions

- **Reconhecer a resposta:** uma mensagem de texto do usuário autorizado que responde (`ReplyToMessage`) a uma mensagem **do próprio bot** (`From.IsBot`) cujo texto é exatamente uma das perguntas abaixo. Qualquer outra resposta (a um texto diferente, a uma mensagem do usuário, a uma foto) segue o fluxo normal. Os textos das perguntas ficam em constantes e servem de chave.
- **Perguntas:** "⏰ O que devo lembrar?", "🛒 O que anoto na lista da Semana?" e "🛒 O que anoto na lista do Mês?".
- **Resposta forçada:** a pergunta é enviada com `ForceReply` e `InputFieldPlaceholder` ("Ligar pro banco" para o Lembrete; "arroz, feijão" para as listas). O `ForceReply` não é seletivo (chat privado).
- **Resposta que é comando:** se o texto da resposta começa com `/`, vale o fluxo de comandos (a resposta não é tratada como texto da pergunta). Isso cobre o usuário que desiste da pergunta e manda outro comando, e é a mesma regra que a legenda de imagem usa.
- **Resposta sem texto utilizável:** em branco ou só espaços não chega aqui (o Telegram não envia). Para o Lembrete, o texto da resposta é o texto do Lembrete (mesmas regras de título e sanitização). Para as listas, a resposta passa pelas regras de `/compras <itens>`: se não sobrar nenhum Item (`,,`), responde o texto de uso de sempre.
- **Lembrete:** `/lembrete` vazio (inclusive `/lembrete@bot` e só espaços) deixa de responder "Use /lembrete <texto>" e passa a responder a pergunta. A resposta do usuário é tratada como `/lembrete <resposta>`: o `telegram_message_id` do Lembrete é o da mensagem de resposta, e o aviso na hora marcada responde a essa mensagem. Um reprocessamento da resposta não cria outro Lembrete (regra já existente).
- **Compras, botão:** as mensagens de lista que o `/compras` mostra (inclusive "Não há lista … ativa" e a lista sem Itens) ganham, por último, um botão **➕ Adicionar** com `callback_data` `cmp:a:<s|m>` (a letra do tipo, como em `cmp:t:`; não leva `criada_em`, porque a adição vai para a lista ativa no momento da resposta). O botão fica sempre depois dos botões de Item e conta no limite de 100 botões do teclado, por isso o limite de Itens mostrados continua 99.
- **Compras, toque no botão:** responde com uma mensagem nova (a pergunta, com `ForceReply`), sem editar a lista, e encerra o "carregando". O `Resposta` já descreve só a intenção; para um callback poder enviar uma mensagem nova, `Resposta.Envio` passa a valer também para updates de callback (o worker envia como resposta à mensagem em que o botão foi tocado). Isso é mudança no worker, sem teste automatizado (validada à mão).
- **Compras, a resposta:** é tratada como `/compras <itens>` (Semana) ou `/compras /mes <itens>` (Mês), conforme a pergunta: mesma gravação, mesmas regras de duplicata, mesma resposta.
- **Fora do escopo:** `/feito` vazio (já funciona de primeira); Mini App; perguntar para outros comandos; cancelar a pergunta pelo bot (o "x" do campo de resposta do próprio Telegram faz isso); guardar a pergunta no Vault.

## Testing Decisions

- **O que é um bom teste:** comportamento externo do handler: dado um `Update` (comando, toque ou resposta com `ReplyToMessage`), qual `Resposta` volta (texto, teclado, `ForceReply`) e quais arquivos mudam no Vault temporário.
- **Seam principal, o handler:** com Vault temporário real e `FakeTimeProvider`, como nos Lembretes e nas Listas de Compras. Cobertura esperada: `/lembrete` vazio devolve a pergunta com `ForceReply`; a resposta cria o Lembrete (frontmatter com o id da resposta) e devolve os botões de horário; reprocessamento da resposta; resposta a uma mensagem que não é a pergunta vira Nota; resposta a uma mensagem do usuário com o mesmo texto não conta; resposta que começa com `/` executa o comando; botão "➕ Adicionar" na lista da Semana, na do Mês, sem lista ativa e depois de marcar um Item; toque devolve a pergunta certa; a resposta anota na lista certa (criando-a se preciso) e responde como `/compras <itens>`; resposta sem Itens responde o uso; toque de usuário não autorizado ignorado.
- **Fora dos testes automatizados:** o envio da mensagem nova a partir de um callback (worker) e a aparência do `ForceReply` no app. Validados à mão no celular: tocar no comando do menu, ver o campo de resposta aberto, responder, e o mesmo para o botão "➕ Adicionar".
- **Prior art:** `TelegramUpdateHandlerTests.Lembretes.cs`, `.Compras.cs`, `.ComprasVer.cs` e `.Callbacks.cs`.

## Further Notes

- Vem do uso no celular: o menu "/" do Telegram envia o comando imediatamente, e o bot não tem como mudar isso (é do app). A pergunta com resposta forçada é o jeito de o bot pedir o texto que falta.
- Substitui o critério "`/lembrete` sem texto responde 'Use /lembrete <texto>'" do ticket 02 de `../lembretes-agendados/`. O texto de uso continua para `/compras` com subcomando inválido.
- Vocabulário conforme `GLOSSARY.md`: **Lembrete**, **Lista de Compras**, **Item**. A "pergunta" não é um termo do domínio.
