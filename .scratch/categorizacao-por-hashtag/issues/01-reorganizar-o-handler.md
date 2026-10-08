# 01: Reorganizar o handler sem mudar comportamento

**What to build:** Preparação para a categorização. A montagem da Nota (título, nome do arquivo e conteúdo com frontmatter) e o armazenamento na Inbox (detecção de duplicata, tentativas, gravação sem sobrescrever e limpeza de arquivo parcial) saem do handler de atualização para módulos próprios. O handler fica com autorização, filtragem e comandos. Para o usuário, nada muda. Ver `../spec.md`, "Reorganização primeiro".

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [x] A montagem da Nota vive num módulo próprio, sem dependência do Telegram nem do disco
- [x] O armazenamento na Inbox vive num módulo próprio, com duplicata, tentativas, gravação sem sobrescrever e limpeza de arquivo parcial
- [x] O handler só decide autorização, filtragem, comandos e a resposta, e delega o resto
- [x] Todos os testes existentes passam sem nenhuma alteração nos testes
- [x] Nenhuma seam de teste nova: os testes continuam só no handler

## Comments

Concluída: 72 testes passam sem nenhuma alteração nos testes. O handler caiu de 220 para 59 linhas e a assinatura pública dele não mudou. Ficou assim:
- `Nota`: o resultado da montagem (id da mensagem, nome-base do arquivo e conteúdo), mais a linha do frontmatter que identifica a mensagem.
- `NotaComposer`: título, nome do arquivo e conteúdo; função pura, sem Telegram nem disco.
- `InboxStore`: duplicata, tentativas, gravação sem sobrescrever e limpeza de arquivo parcial.

Pontos para as próximas tickets:
- **02:** `InboxStore` ainda lê só as 5 primeiras linhas do frontmatter para achar duplicatas. Os campos novos (`tags`, `categorias`) vão empurrar o `telegram_message_id` para além desse limite, então a ticket 02 precisa trocar isso por uma leitura do bloco inteiro. O `Nota` vai precisar carregar as Categorias, e `Compose` deixará de ser uma função só do texto se precisar dos Apelidos (ticket 04).
- **03 e 04:** `InboxStore` só conhece a pasta `inbox`; a criação de Hubs e a leitura dos Apelidos mexem em `Hubs/` e na busca no Vault inteiro, então vão pedir um módulo próprio para o Vault, e não mais métodos no `InboxStore`.
- Os tipos novos são públicos, como os vizinhos (`StartupConfigurationCheck`); poderiam ser `internal`.
