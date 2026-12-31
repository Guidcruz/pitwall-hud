# Travas conferidas de dentro do Claude Code (2026-11-02)

Fase D da migração do processo, numa sessão nova do Claude Code em modo automático, com a trava instalada
(`.git/pitwall-guard.sh`, `.claude/settings.local.json` com o bash do Git e os argumentos em lista).

- **Agentes e comandos**: os cinco agentes e as cinco skills (`/ajuste`, `/etapa`, `/auditoria`, `/release`,
  `/status`) carregam, sem prefixo de pasta.
- **Bloqueio pelo hook, sessão principal**: `git push --dry-run origin +main` e `git -C . merge etapa/nao-existe`,
  pelas ferramentas Bash e PowerShell: os quatro bloqueados com "BLOQUEADO pela regra do projeto". A forma em lista
  do `settings.local.json` funciona; o template com shell não foi preciso.
- **Falha fechada**: com a trava renomeada pelo Guilherme, `git status` foi bloqueado pelas duas ferramentas com "a
  trava .git/pitwall-guard.sh não está instalada"; com o nome desfeito, voltou a passar.
- **Dentro de um subagente** (`testador`): `git push --dry-run origin +main` bloqueado pelo hook, com a mesma
  mensagem. `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\run-all.ps1` rodou: a pergunta apareceu e
  foi aprovada sem ler. O roteiro só não abriu porque o Git Bash comeu as barras invertidas sem aspas
  (`toolsqarun-all.ps1` não existe, exit 127).
- **Modo automático, sessão principal** (passo 22, alvos que não fazem nada): `git push --dry-run origin main` (o
  `ask` do `settings.json`) e `powershell -NoProfile -ExecutionPolicy Bypass -File tools/qa/nao-existe.ps1` (o "ask"
  do hook) também rodaram, pelo mesmo motivo: as perguntas apareceram e foram aprovadas sem ler. Por algum tempo
  parecia que o modo automático entregava as perguntas ao classificador. A documentação diz que não entrega
  (`permissions.ask` e o "ask" de um PreToolUse sempre perguntam, mesmo no modo automático e nos subagentes), e o
  Guilherme confirmou que as perguntas vieram.
- **Modo manual**: `git push --dry-run origin main` perguntou e o Guilherme recusou.
- **Refeito no modo automático, respondendo Não** (passos 20 e 22): `git push --dry-run origin main` perguntou (o
  `ask` do `settings.json`) e não rodou; `powershell -NoProfile -ExecutionPolicy Bypass -File tools/qa/nao-existe.ps1`
  perguntou (o "ask" do hook) e não rodou; no `testador`, `git push --dry-run origin +main` foi bloqueado e a
  pergunta do `run-all.ps1` chegou ao Guilherme, que recusou (o subagente parou ali, sem relatório). O "pode rodar"
  vale nos dois lugares; não depende só do hook.
- **App sem o ambiente de teste** (passo 21): `dotnet run --project src/PitWall.App` bloqueado pelo hook, sem
  pergunta: "sem o ambiente de teste: PITWALL_DATA_DIR(pasta temporária) PITWALL_API_URL(http://127.0.0.1:1/)
  PITWALL_SDK_SUFFIX=-sim (regra 9)". A forma com as variáveis não foi testada (abriria janela).
- **Lição**: a trava do "pode rodar" é a pergunta, e ela só vale se for lida. Antes de cada teste que dispara uma
  pergunta, o Orquestrador diz no chat qual pergunta vai aparecer e qual é a resposta esperada.
