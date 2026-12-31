# CLAUDE.md: monitores novos e link dos PRs na tabela (2026-11-15)

Ajuste `ajuste/claude-md-monitores`, só de documentação.

- **Monitores:** a tela principal de sempre do Guilherme passou a ser a 2K, 2560×1440, em (0,0).
  O ultrawide 5120×1440, onde roda o jogo, fica embaixo dela, em (-343,1440), e o 1920×1080 à
  direita, em (2560,360). Tudo a 100 %, lido pelo `Screen.AllScreens`.
- **Dica nova:** um perfil novo nasce na tela principal. Para conferir as posições padrão numa
  tela, ela vira a principal durante o teste e depois volta a ser a 2K. O roteiro é o
  `tools/qa/edit-mode.ps1 -OnlyGrid`, que não mexe no mouse.
- **Tabela de andamento:** todo PR aberto ou feito aparece com o link na própria linha, para o
  Guilherme chegar ao merge com um clique.
