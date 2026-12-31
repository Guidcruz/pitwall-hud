# CLAUDE.md: VS Code minimizado nos testes de overlay (2026-11-21)

Branch `ajuste/minimizar-vscode`, a partir da `main` em `7d7ed04`. Aprovado pelo Guilherme em 2026-11-21, caminho
leve (`/ajuste`), só de docs.

## O que mudou
- Pedido do Guilherme: "quando precisar testar overlay pode minimizar o vscode e depois voltar ele para deixar melhor a
  analise". Com o VS Code aberto por cima, a tela e as fotos dos testes de overlay ficavam poluídas.
- Item novo no `CLAUDE.md`, seção "Tela, jogo e ambiente de teste", logo depois do "Nunca com o iRacing aberto": nos
  testes na tela com overlays e nas fotos dos roteiros, o VS Code pode ser minimizado antes de abrir o app e é
  restaurado no fim. Só a janela do VS Code é tocada, nada mais na área de trabalho.
- Na corrida de conferência, com o jogo aberto, nada muda sem o Guilherme pedir.

## O que não mudou
- Código, `tools/qa`, `.claude/`, `.githooks/` e o hook. Os roteiros ainda não minimizam nada sozinhos; se um dia
  passarem a fazer isso, é outro ajuste.
