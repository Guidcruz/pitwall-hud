# CLAUDE.md: a regra das branches depois da exclusão automática no GitHub (2026-11-18)

Branch `ajuste/claude-md-branches`, a partir da `main` em `e1c5585`. Aprovado pelo Guilherme em 2026-11-18, caminho
leve (`/ajuste`), só de docs.

## O que mudou
- O Guilherme ligou no GitHub a opção "Automatically delete head branches": a branch remota some sozinha no merge do
  PR. O `CLAUDE.md` dizia "Branches ficam guardadas; ninguém apaga", o que deixava de ser verdade no servidor.
- Agora diz: os agentes nunca apagam branch, nem local nem remota; no GitHub, ela some no merge do PR; as cópias
  locais ficam guardadas. Nada mais do `CLAUDE.md` foi tocado.
- Linha nova em `docs/decisoes.md`, com o porquê: o merge commit guarda os commits, e o PR guarda o diff.

## O que não mudou
- `.claude/`, `.githooks/` e o hook: a trava que impede os agentes de apagar branch continua igual.
