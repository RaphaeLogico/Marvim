# Épico: Operação (logs, histórico de pedidos, quedas e serviço do Windows)

Status: ready-for-agent

## Problem Statement

Hoje o Marvim roda numa janela de console (`dotnet run` ou Visual Studio) e só escreve no console. Quando a janela fecha, o PC reinicia ou o processo cai, os logs somem junto, e eu não tenho como saber quando ele caiu, por quanto tempo ficou fora nem por quê. Também não tenho um registro do que pedi ao bot e do que ele fez: se uma Nota, um Lembrete ou uma compra parece não ter sido feita, não há onde conferir. E eu quero que o Marvim rode sozinho, de um jeito independente e leve, sem precisar de uma janela aberta.

## Solution

O Marvim passa a gravar dois registros em arquivo, fora do Vault:

- um **log técnico** (o que o console mostra hoje: avisos, erros, tentativas e pilhas), um arquivo por dia, guardado por 30 dias;
- um **histórico de pedidos**, uma linha por coisa que pedi ao bot (e por Lembrete que ele disparou), com o que mandei, o que ele fez e o que respondeu, guardado para sempre.

Ele também percebe quando volta de uma queda (e não de um desligamento normal) e me avisa no Telegram, com o período em que ficou fora e a última falha registrada. E passa a rodar como **serviço do Windows**, com a minha conta, subindo com o Windows e reiniciado automaticamente se cair. Três scripts PowerShell instalam, atualizam e desinstalam o serviço. Não há instalador. Rodar com `dotnet run` para desenvolver continua igual.

## User Stories

1. Como usuário, quero que os logs do Marvim fiquem gravados em arquivo, para entender o que aconteceu depois que a janela fechou ou o processo caiu.
2. Como usuário, quero um arquivo de log técnico por dia, para achar rápido o dia de um problema.
3. Como usuário, quero que os logs técnicos com mais de 30 dias sejam apagados sozinhos, para não encher o disco.
4. Como usuário, quero que os logs fiquem fora do Vault, para não poluírem o Obsidian nem a busca dele.
5. Como usuário, quero escolher a pasta dos logs por uma variável no `.env`, para guardá-los onde eu quiser.
6. Como usuário, quero que, sem configuração, os logs fiquem numa pasta `logs` ao lado do executável, para tudo ficar junto da instalação, qualquer que seja a conta que roda o Marvim.
7. Como usuário, quero mudar o nível de detalhe do log técnico (por exemplo, ligar o Debug por um dia) editando um arquivo de configuração, sem recompilar nem reinstalar.
8. Como usuário, quero que o console continue mostrando os logs quando rodo com `dotnet run`, para desenvolver como hoje.
9. Como usuário, quero que o log técnico nunca mostre a chave da IA nem o token do Telegram, para poder compartilhá-lo ao pedir ajuda.
10. Como usuário, quero um histórico de tudo que pedi ao bot, para conferir depois o que mandei e o que ele fez.
11. Como usuário, quero que cada entrada do histórico tenha a hora (de Lisboa) e o id da mensagem, para cruzar com o Telegram.
12. Como usuário, quero que o histórico diga o tipo do pedido (texto, comando, foto, PDF, voz, toque num botão, resposta a uma pergunta), para filtrar por tipo.
13. Como usuário, quero que o histórico guarde o texto completo do que mandei, para saber exatamente o que pedi.
14. Como usuário, quero que, numa mensagem de voz, o histórico tenha a transcrição, para saber o que o bot entendeu.
15. Como usuário, quero que o histórico guarde a resposta que o bot me deu (incluindo o toast de um botão e as edições de mensagem), para saber o que ele fez.
16. Como usuário, quero que o histórico registre quanto tempo o pedido levou, para notar quando a IA ou o Vault ficaram lentos.
17. Como usuário, quero que o histórico registre o erro quando um pedido falhou, para ligar a falha ao log técnico.
18. Como usuário, quero que fotos, PDFs e áudios não sejam copiados para o histórico, só referenciados (nome do arquivo e tamanho), para ele continuar pequeno.
19. Como usuário, quero que o disparo de um Lembrete também entre no histórico, para saber se e quando cada Lembrete foi enviado.
20. Como usuário, quero o histórico num arquivo por dia, em JSON Lines, para poder buscá-lo e processá-lo depois (inclusive gerar uma nota no Obsidian, num futuro ticket).
21. Como usuário, quero que o histórico seja guardado para sempre, porque ocupa pouco.
22. Como usuário, quero que o histórico continue sendo gravado mesmo que eu mude a configuração do log técnico, para nunca desligá-lo por engano.
23. Como usuário, quero que uma falha ao gravar o histórico (disco cheio, pasta sem permissão) nunca impeça o bot de responder, para o histórico não virar um ponto de falha.
24. Como usuário, quero que mensagens de outros usuários (que o bot ignora) não entrem no histórico com o conteúdo delas, só um registro técnico de que foram ignoradas.
25. Como usuário, quero que o log técnico registre quando o Marvim sobe e quando é desligado normalmente, com a versão, para saber o que estava rodando.
26. Como usuário, quero que exceções não tratadas fiquem registradas antes de o processo morrer, para saber por que ele caiu.
27. Como usuário, quero que o Marvim perceba, ao subir, que da última vez não foi desligado normalmente, para distinguir uma queda de um desligamento.
28. Como usuário, quero saber quando ele caiu (o último sinal de vida, com precisão de um minuto) e quanto tempo ficou fora, para avaliar o impacto.
29. Como usuário, quero receber no Telegram, ao voltar de uma queda, um aviso como "⚠️ Voltei. Fiquei fora de 14:32 a 15:10 (38 min)", para saber que algo aconteceu sem abrir o log.
30. Como usuário, quero que o aviso traga a última falha registrada antes da queda, quando houver, para ter uma pista da causa.
31. Como usuário, quero que um desligamento normal (parar o serviço, Ctrl+C, reiniciar o Windows pelo menu) não gere aviso, para não receber alarme falso.
32. Como usuário, quero que o PC dormir e acordar não gere aviso, porque o processo não morreu.
33. Como usuário, quero que a primeira partida (sem registro anterior) não gere aviso.
34. Como usuário, quero que, se o aviso não puder ser enviado (Telegram fora), a queda continue registrada no log técnico, para nada se perder.
35. Como usuário, quero rodar o Marvim como serviço do Windows, para ele subir com o Windows, sem janela e sem eu fazer login.
36. Como usuário, quero que o serviço rode com a minha conta do Windows e não como `LocalSystem`, porque o bot recebe conteúdo da internet.
37. Como usuário, quero que o Windows reinicie o serviço sozinho 1 minuto depois de uma queda, até 3 vezes, zerando a contagem depois de um dia, para ele se recuperar sem mim.
38. Como usuário, quero que o serviço leia o `.env` que fica ao lado do executável, para configurar a instalação sem depender da pasta do repositório.
39. Como usuário, quero que o `dotnet run` continue achando o `.env` do repositório, para desenvolver como hoje.
40. Como usuário, quero um script que publique o Marvim em `C:\Marvim\`, copie o `.env`, crie o serviço com a minha conta, configure o reinício automático e o inicie, para instalar sem decorar parâmetros do `sc`.
41. Como usuário, quero um script que pare o serviço, publique a versão nova por cima e inicie de novo, para atualizar depois de cada mudança.
42. Como usuário, quero um script que pare e remova o serviço, para desinstalar de forma limpa.
43. Como usuário, quero que os scripts digam o que estão fazendo e parem com uma mensagem clara se algo falhar (sem administrador, serviço já existe, `.env` faltando).
44. Como usuário, quero digitar a senha da minha conta só no prompt do Windows durante a instalação, para ela nunca ficar em arquivo nem passar pelo Claude.
45. Como usuário, quero que dois Marvim rodando ao mesmo tempo (o serviço e um `dotnet run` esquecido) sejam evitados ou ao menos fiquem evidentes no log, porque o Telegram entrega cada update a um só e eles brigariam pelo polling.

## Implementation Decisions

- **Log técnico com NLog** (ADR 0004 novo, no lugar do Serilog que eu tinha proposto; NLog é o que o usuário conhece). O NLog entra como provedor do `ILogger` do host (pacote de integração com o Generic Host). O código continua usando `ILogger<T>` e nada nos fluxos muda. Alvos: console (como hoje) e arquivo diário em `<logs>/tecnico/`, com arquivamento de 30 dias. A configuração fica num `nlog.config` copiado para a saída, relido automaticamente quando muda. Nada no log técnico pode conter a chave da IA ou o token do Telegram (os pontos que hoje já os escondem continuam valendo; o `GeminiCliente` manda a chave por cabeçalho).
- **Pasta dos logs:** `MARVIM_LOGS` no `.env`; sem ela, `logs` ao lado do executável (a pasta da aplicação, não a pasta atual). Dentro dela, `tecnico/` e `historico/`. A pasta é criada se não existir. A resolução é uma função pura e testável, junto da configuração existente.
- **`.env`:** o Marvim procura primeiro ao lado do executável e, se não achar, pela pasta atual e as acima, como hoje. Assim o serviço (cuja pasta atual é a do sistema) acha o `.env` da instalação, e o `dotnet run` acha o do repositório. Variáveis já definidas no ambiente continuam valendo mais que o arquivo.
- **Histórico de pedidos** (módulo novo, fora do NLog):
  - Porta `IHistoricoDePedidos` com um único método de registro de uma `EntradaDoHistorico`. O adapter de produção grava em `<logs>/historico/AAAA-MM-DD.jsonl` (dia de Lisboa), uma linha JSON por entrada, em UTF-8, acrescentando ao fim e com escrita serializada entre threads. Qualquer falha de disco é engolida e vai para o log técnico como aviso; o bot nunca falha por causa do histórico.
  - **Quem registra é o `TelegramPollingWorker`**, depois de processar cada update (com sucesso ou não), e o worker de Lembretes, depois de cada disparo. O handler não muda.
  - **A entrada é montada por uma função pura** a partir do `Update`, da `Resposta` (ou da exceção) e da duração. Campos: `quando` (ISO 8601 com o fuso de Lisboa), `update_id`, `mensagem_id`, `tipo` (`texto`, `comando`, `foto`, `pdf`, `documento`, `voz`, `botao`, `resposta`, `lembrete_disparado`, `outro`), `conteudo` (o texto, a legenda ou o `callback_data`, completos), `anexo` (nome, tipo e tamanho do arquivo, sem o conteúdo), `resposta` (os textos de envio, segundo envio, edição, edição de outra mensagem e toast, na ordem), `duracao_ms` e `erro` (tipo e mensagem da exceção, ou null).
  - **"O que o bot fez" é o texto da resposta** ("✅ Nota criada", "⏰ Lembrete agendado para …", a prévia do Recibo). A transcrição de uma voz está na primeira linha da prévia (`🎙️ "<fala>"`), então ela entra pela resposta. Não há ações estruturadas (caminho do arquivo criado etc.); isso exigiria mexer em todos os fluxos do handler e foi descartado com o usuário.
  - Updates de outros usuários não entram no histórico (o handler já os ignora; o log técnico já os registra como aviso, sem conteúdo).
- **Detecção de queda** (módulo novo, um `BackgroundService` ou parte do ciclo de vida do host):
  - Um arquivo de estado pequeno em `<logs>/` guarda o instante do último batimento e se o último desligamento foi limpo. O batimento é gravado a cada minuto (pelo `TimeProvider`). O desligamento normal do host (parar o serviço, Ctrl+C, desligar o Windows) grava "limpo".
  - Na partida: sem arquivo → primeira partida, nada a avisar. Arquivo "limpo" → nada a avisar. Arquivo sem "limpo" → queda: o último batimento é o início, a partida atual é o fim. O log técnico registra a queda, e o bot manda ao usuário autorizado o aviso com o período (horas de Lisboa e duração) e, se houver, a última linha de erro do log técnico do dia da queda.
  - PC que dorme não mata o processo, então não gera partida nem aviso.
  - Exceções não tratadas (do domínio da aplicação e de tarefas não observadas) são registradas no log técnico e o NLog é esvaziado antes de o processo terminar.
  - A partida e o desligamento limpo vão para o log técnico com a versão do assembly.
  - O envio do aviso usa o cliente do Telegram já registrado; se falhar, fica só no log técnico.
- **Serviço do Windows:** o host usa a integração de serviço do Windows da Microsoft (pacote do próprio .NET). Fora de um serviço, ela não faz nada, então o `dotnet run` continua igual. O nome do serviço é `Marvim`.
- **Instância única:** um mutex nomeado global impede um segundo Marvim de subir; o segundo registra no log técnico e sai com código de erro, para o serviço e um `dotnet run` esquecido nunca disputarem o polling.
- **Scripts PowerShell** (em `scripts/`), para rodar como administrador:
  - `instalar-servico.ps1`: confere se é administrador; publica a aplicação (Release, dependente do runtime) em `C:\Marvim\` (parâmetro); copia o `.env` do repositório se não houver um no destino; pede a conta e a senha pelo prompt do Windows (`Get-Credential`); cria o serviço `Marvim` com início automático e essa conta; configura o reinício (1 min, até 3 vezes, contagem zerada após 1 dia); inicia o serviço e mostra o status.
  - `atualizar-servico.ps1`: para o serviço, publica por cima (mantendo `.env`, `nlog.config` editado e `logs/`) e inicia de novo.
  - `desinstalar-servico.ps1`: para e remove o serviço; não apaga a pasta nem os logs.
  - A conta do serviço precisa do direito "Fazer logon como serviço"; o Windows concede ao configurar pelo Gerenciador de Serviços, e o script avisa se a criação falhar por isso.
- **Ordem dos tickets (épico com quatro):** 1) NLog e log técnico em arquivo, com a pasta de logs, o `.env` ao lado do executável e o ADR 0004; 2) histórico de pedidos; 3) detecção de queda e aviso; 4) serviço do Windows, instância única e scripts.

## Testing Decisions

- Um bom teste olha só o comportamento visível de fora: o que vai para o arquivo, o que o bot envia, o que o worker registra. Nada de conferir chamadas internas do NLog ou detalhes de implementação.
- **Histórico, no worker de polling:** os testes de `TelegramPollingWorkerTests` (bot falso) ganham um histórico falso e conferem a entrada registrada para um update com sucesso, um que lança e um que não gera resposta. Prior art: `TelegramPollingWorkerTests`.
- **Montagem da entrada (função pura):** testes diretos com updates de cada tipo (texto, comando, foto com legenda, PDF, imagem como arquivo, voz, botão com e sem toast, resposta a uma pergunta) e com respostas de cada forma (envio, segundo envio, edição, edição de outra mensagem). Prior art: os testes de mensagens (`ReciboMensagensTests`, `VozMensagensTests`).
- **Disparo de Lembretes:** o teste de disparo existente confere a entrada `lembrete_disparado`. Prior art: `DisparoDeLembretesTests`.
- **Gravador em arquivo:** contra uma pasta temporária: uma linha por entrada, JSON válido e legível de volta, um arquivo por dia de Lisboa (inclusive na virada do dia e na mudança de hora), acentos e emojis preservados, escrita concorrente sem linhas misturadas, falha de disco (pasta somente leitura) sem exceção.
- **Detecção de queda:** com `FakeTimeProvider` e pasta temporária: primeira partida, partida depois de desligamento limpo, partida depois de queda (período e texto do aviso), batimentos avançando, falha ao enviar o aviso. O envio usa o bot falso (`FakeTelegramBot`).
- **Configuração:** a resolução da pasta de logs (com e sem `MARVIM_LOGS`) e a busca do `.env` (ao lado do executável primeiro). Prior art: `ConfiguracaoDaIATests`, `ConfigurationValidationTests`.
- **NLog, serviço do Windows, mutex e scripts:** sem teste automatizado. Validação manual: subir o executável de uma pasta temporária com token falso e conferir os arquivos em `logs/`; o usuário roda os scripts como administrador e confere o serviço, o reinício (matando o processo) e o aviso de queda no Telegram.

## Out of Scope

- Instalador (MSI, Setup.exe) e atualização automática.
- Mandar logs para serviços externos (Seq, Application Insights, Event Log do Windows).
- Uma nota no Obsidian gerada a partir do histórico (possível ticket futuro).
- Ações estruturadas no histórico (caminhos dos arquivos criados, itens marcados um a um).
- Monitoramento externo que avise quando o Marvim está fora (só dá para avisar ao voltar).
- Rodar em Linux ou como contêiner.
- Rotação ou compressão do histórico de pedidos.

## Further Notes

- Decidido com o usuário em 2026-10-17 (sabatina): NLog em vez de Serilog; dois registros separados; histórico em JSONL fora do Vault, para sempre; log técnico 30 dias; serviço do Windows com a conta do usuário e reinício automático; scripts sem instalador; "o que o bot fez" tirado do texto da resposta.
- Privacidade: o histórico guarda tudo o que o usuário escreveu e falou (transcrições). Ele é tão sensível quanto o Vault e fica fora dele, na pasta da instalação.
- O ADR 0003 (Confirmações em memória) continua valendo: o reinício automático descarta as Confirmações abertas, como qualquer reinício.
- Vocabulário: **Nota**, **Lembrete**, **Recibo**, **Confirmação**, **Anexo** (ver `GLOSSARY.md`). "Histórico de pedidos" e "queda" são termos novos deste épico; se pegarem, entram no glossário no ticket 2.
