# Etapa só de docs: o PitWall no orquestrador geral (2026-12-16)

## Estado final
- **Feito**, sem tela e sem código: o PitWall passa a ser trabalhado pelo orquestrador geral
  (`C:\Projetos\GuiRacingApps`), junto com AppLauncher, PadMap, o site e o Garagem iRacing. Não há
  mais sessão do Claude Code aberta neste repositório.
- Saem `.claude/agents/` (desenvolvedor, revisor, testador, auditor, escritor) e `.claude/skills/`
  (ajuste, auditoria, etapa, release, status). Os papéis equivalentes são `dev-pitwall`, `revisor`,
  `testador-regressao`, `auditor-projeto`, `escritor` e `integrador-release`, no orquestrador geral.
  A lista técnica da release (`release/SKILL.md`) volta para lá na primeira release, pelo histórico
  do git.
- `CLAUDE.md`: vale inteiro, menos o processo descrito em "Quem trabalha aqui", que aponta o
  orquestrador geral; fechamento com o "📍" e o quadro de lá. Travas: o `guard.sh` e o `.githooks/pre-push` não
  mudam; o `.claude/settings*.json` daqui deixa de ser carregado (detalhe no _Andamento_).
- `docs/papeis.md` vira história; `docs/10`, modelo de PR e `.gitignore` sem as skills.

_Andamento (2026-12-16)_

Pedido e autorização do Guilherme na conversa do orquestrador geral, em 15/12: "quero fazer tudo por
aqui até o desenvolvimento [...] nao quero 2 vscode aberto somente esse e tudo certralizado aqui",
"até os agentes de la na oqueria usar os de la e sim continuar por aqui, pelo que estamso definindo"
e "se for preciso mudar aforma de desenvolver por aqu isem problemas" (GR-007; substitui o GR-006,
cancelado). Branch `etapa/gr-007-orquestrador`, da `main` em `4d0ef42`, no worktree
`C:\Users\guidc\pw-wt\gr-007-orquestrador`. Aplicada pelo Orquestrador geral; caminho: etapa só de
docs (revisor e PR).

Do lado do orquestrador geral (commit `db51908` do `guiracing-orquestra`): o `guard.cjs` passa todo
comando que cita este repositório pela `.git/pitwall-guard.sh`, com a sessão "na main" daqui (41 casos
certos, os do PitWall decididos pela trava daqui); o `settings.json` de lá ganhou as proibições deste
(pasta de dados real, chaves, `gh release` no público, `gh pr merge` no `pitwall-src`).

Rodada 1 do revisor (6 DEVE, 8 NIT), aplicada em `9a0dd29`: no `CLAUDE.md`, "Quem trabalha aqui"
ganhou o parágrafo das travas (o `.claude/settings.json` e o `settings.local.json` daqui ficam no
repositório, mas não são mais carregados; as proibições estão no `settings.json` do orquestrador
geral, e o `guard.cjs` de lá chama a `.git/pitwall-guard.sh`), "Este PC" diz que o orquestrador
geral chama a trava instalada e "Repositórios", que o `simracing-tools-web` está no mesmo
orquestrador. Os portões que estavam no `docs/papeis.md` foram para o `CLAUDE.md` de lá, seção
"Portões do PitWall". Rodada 2 (2 DEVE, 3 NIT): esta nota enxugada, e o que vale de "Quem
trabalha aqui" ficou explícito (o processo sai, o parágrafo das travas fica).
