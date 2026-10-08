# 03: Título e nome de arquivo robustos

**What to build:** Qualquer mensagem de texto gera um nome de arquivo válido no Windows e seguro para wikilinks no Obsidian, e uma Nota nunca sobrescreve outra. Ver `../spec.md`.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Os caracteres `\ / : * ? " < > | # ^ [ ]` e de controle são removidos do título
- [x] O título é cortado em 60 caracteres depois de sanitizar e aparar os espaços
- [x] Mensagens com menos de 3 palavras usam as palavras que tiverem
- [x] Um título vazio depois da sanitização gera `yyyy-MM-dd HHmm.md`
- [x] Colisões de nome recebem ` (2)`, ` (3)`… antes da extensão
- [x] Testes do handler cobrindo cada caso, inclusive uma URL longa como primeira palavra

## Comments

Implementada no `TelegramUpdateHandler`, com testes num Vault temporário real. Pontos para as próximas tickets:
- As 3 palavras são escolhidas **antes** da sanitização, e palavras que ficam vazias são descartadas. Por isso `"? comprar ? pão"` vira o título `comprar`, e não `comprar pão`. Um teste fixa esse comportamento.
- O corte em 60 caracteres não parte um emoji ao meio.
- A gravação usa `FileMode.CreateNew`, então nunca sobrescreve. Se uma gravação falhar no meio, pode sobrar um arquivo parcial, e a tentativa seguinte o trata como colisão (` (2)`). A ticket 05 precisa apagar o arquivo parcial ao fazer as retentativas.
- O handler acumula várias responsabilidades (autorização, título, nome de arquivo, gravação, frontmatter). Se a 04 e a 05 o deixarem difícil de ler, vale extrair o título e a gravação para classes próprias.
