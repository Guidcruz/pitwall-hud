# Processo alinhado: papéis, skills e `CLAUDE.md` de acordo (2026-11-23)

_Andamento (2026-11-23)_

Item 3 da auditoria geral de 23/11 (L.27; decisões 8, 9, 16, 17, 18, 20 e 21; achados R1, R3, R4, R5, R8, R10 a R13,
R15 e R16), aprovado pelo Guilherme ("pode começar"). Branch `etapa/processo-alinhado`, criada da `main` em
`f3c3eff`, no worktree `C:\Users\guidc\pw-wt\etapa-processo`. Só documentação de processo: nada em `src/`, `tools/`
ou `.claude/hooks/`; do `.githooks/pre-push`, só o comentário do cabeçalho. Nada foi aberto na tela.

## O que mudou

- **A corrida no `testador.md` (R1).** O roteiro dizia "build Debug", "Mostrar em: sempre no carro" e dois monitores,
  valores que já tinham divergido do `CLAUDE.md`. Agora diz "montada como no `CLAUDE.md`" e lista só o que vem do
  testador (pista, o que olhar, prints, o que medir, as pendências). Nos outros agentes e skills, nenhum valor
  copiado tinha divergido: o ambiente de teste do `desenvolvedor.md`, do `testador.md`, do `revisor.md` e do
  `auditor.md` bate com o `CLAUDE.md` desde a L.26.
- **Worktrees e `git -C` (R2, R3, decisão 16).** Seção nova "Branches e worktrees" no `docs/papeis.md`: um worktree
  por branch em `C:\Users\guidc\pw-wt\<slug>`, criado pelo Orquestrador; commit, `merge main` e conferências com
  `git -C <wt>` (o `cd <wt> && git commit` não serve: o hook lê a branch da pasta da sessão); depois do merge, o
  `git worktree remove` com pergunta, sem apagar a branch; o "Permission denied" em `.git\worktrees\<nome>` limpo
  pelo Guilherme (`attrib -R -P` e `Remove-Item`). Uma frase no `CLAUDE.md` (Quem trabalha aqui) aponta para ela.
  O `desenvolvedor.md` deixou de criar a branch na pasta da sessão; o `testador.md`, o `/etapa` (passo 3 novo e o
  9), o `/ajuste` (passo 3, o conflito e a remoção) e o `/release` (o worktree da release) seguem o mesmo. O `/etapa`
  não faz mais `git switch main`: a sessão fica na `main`.
- **Portões depois do veredito (R5, decisão 17).** No `docs/papeis.md` e no passo 6 do `/etapa`: tudo que não for
  só `docs/` ou só roteiro de `tools/qa` volta ao revisor (só o diff novo) e ao testador; só de docs ou só roteiro
  de `tools/qa` pode ficar com o Orquestrador, que confere o diff, e o PR diz isso; "Testador substituído" não existe mais; o
  workflow de CI é a L.33.
- **Quem roda a tela (R11).** No `docs/papeis.md` (a linha "Tela e jogo" e a seção nova) e no passo 8 do `/etapa`:
  com o "pode rodar", o Orquestrador passa ao testador os roteiros de `tools/qa`, com o "pode rodar" escrito no
  pedido; o VS Code pode ser minimizado antes e é restaurado no fim, no mesmo comando; o olho e a corrida são do
  Guilherme.
- **`/release` (R8, decisões 8 e 9).** Pré-condições novas: nenhuma caixa com tela pendente e nenhuma caixa aberta
  de conferência na tela (L.25), e a ordem do lançamento (L.4 → L.1 → L.7 → L.3 com apoiador manual → "lançado").
  Os comandos do Guilherme, em PowerShell: a árvore limpa e o `HEAD` igual ao `origin/main` antes do publish; o
  SHA-256 do instalador, do `.sha256` e das notas comparados por um comando que diz OK ou FALHOU; o
  `gh release create --draft`, a conferência do rascunho e só então o `--draft=false`; depois, o instalador baixado
  do repositório público com o hash comparado e o que o `releases/latest` devolve (`gh release view` sem a tag). A
  branch da versão passa a ser `etapa/release-<versão>`, porque o hook só aceita `etapa/` e `ajuste/` no
  `git -C <wt> merge main`. O Ed25519 do `auditor.md` não foi tocado (L.30).
- **Branches (R10, decisão 20).** O `docs/papeis.md`, o `/etapa`, o `/ajuste`, o `/release` e o comentário do
  `.githooks/pre-push` deixaram de dizer "a branch fica": no GitHub, a branch some no merge se a opção
  "Automatically delete head branches" estiver ligada; a cópia local fica; os agentes nunca apagam branch. Nenhum
  texto afirma o estado da opção, que o Guilherme vai conferir.
- **`pre-push` e o limite do `/ajuste` (R12, R13, decisão 21).** No `docs/papeis.md` (camada 4 das travas): o que o
  `pre-push` não segura (um avanço rápido da main com commits sem revisão, que só o hook dos agentes segura) e de
  onde ele roda: o `core.hooksPath` deste PC aponta para o caminho absoluto da pasta principal, então todo push, de
  qualquer worktree, roda a cópia de lá, na `main` (corrigido na revisão 1; ver abaixo). No
  `docs/papeis.md` e no `/ajuste`: o limite de 3 arquivos fica, e o `a323a65`, de 15/11, é a exceção registrada.
  O mesmo resumo no comentário do `pre-push`, sem mudar nenhuma linha de código.
- **`CLAUDE.md` enxuto (R15).** Saiu o bloco "Detalhes" das regras; ficou um "O que a lista não diz" com só o que a
  lista numerada não tem. "docs × mockup" e "uma etapa por branch" ficaram só nas regras 8 e 10. O formato do
  fechamento ficou só no `CLAUDE.md`: o `docs/papeis.md` e o `/status` dizem "no formato do `CLAUDE.md`". Nenhum
  combinado mudou.
- **Textos soltos (R16).** "nas 44 antigas" virou "nas antigas"; o `escritor.md` diz que o `publish.ps1` não leva o
  `installer/README-releases.md` e que o README público é o Guilherme quem atualiza; o `/ajuste` fixa a data do ok
  em `DD/MM/AAAA`; o `/auditoria` diz que a nota é `AAAA-MM-DD-auditoria.md`, como a de 23/11.

## O que saiu do `CLAUDE.md` e onde o conteúdo continua

| Frase que saiu | Onde continua |
| --- | --- |
| "Quando a especificação e o mockup divergirem, **a especificação em `docs/` vale**." (Leia antes) | Regra 8 |
| "Toda conta fica em `PitWall.Core`, sem dependência de WPF, e tem teste unitário com os exemplos numéricos de `docs/05-calculos.md`." | Regra 1 |
| "Overlays nunca leem o SDK diretamente: leem o `RaceSnapshot` (modelo comum). Isso permite outros jogos no futuro." | Regra 2; o porquê em "O que a lista não diz" |
| "Nada específico do iRacing fora de `PitWall.Connectors.IRacing`. Textos da interface também não citam "iRacing" fora da Ajuda e dos Créditos." | Regra 2 |
| "Desempenho: telemetria lida a 60 Hz numa thread própria; …; alocação por quadro nos caminhos quentes dentro do orçamento medido" | Regra 6; as tabelas a 5–20 Hz, o snapshot imutável e o `SnapshotAllocationTests` em "O que a lista não diz" |
| "Tudo que se usa para correr é grátis. … não invente bloqueios novos." | Regra 4; a lista do `docs/00` em "O que a lista não diz" |
| "Nunca enviar telemetria nem dados pessoais para a internet. A internet só é usada para: …" | Regra 3; o "uma vez" e os envios do usuário em "O que a lista não diz" |
| "Textos de interface sempre via recurso de idioma, nunca fixos no código." | Regra 5 |
| "Commits pequenos, uma etapa do roadmap por branch." (Convenções) | "Commits pequenos." fica; a branch, na regra 10 |
| "Ao terminar uma tarefa: rodar `dotnet build` e `dotnet test`, marcar o item no roadmap e escrever a nota no diário." | Regra 10 |
| "A chave de produção nunca é pedida nem guardada." (Licença) | Regra 9 |
| "Quando `docs/` e o mockup divergem, vale `docs/`." (Planejamento, Mockup) | Regra 8 |

O bloco "Detalhes" virou "O que a lista não diz", com o que só ele tinha: o `RaceSnapshot` como modelo comum para
outros jogos, as janelas WPF com os `WS_EX_*`, as tabelas a 5–20 Hz, o snapshot imutável e o `SnapshotAllocationTests`,
a lista de apoiador no `docs/00`, a chave validada uma vez e os envios do usuário (feedback com diagnóstico opcional,
"Perdeu a chave?").

## Decisões tomadas aqui (a confirmar no PR)

1. **Data do ok do `/ajuste` em `DD/MM/AAAA`** (ex.: `23/11/2026`), como pedido pelo Orquestrador. No histórico, a
   linha "Ok do Guilherme em …" já saiu de três jeitos: `AAAA-MM-DD` (10 vezes), `DD/MM/AAAA` (4) e `DD/MM` (2). As
   antigas ficam como estão; o auditor confere a linha, não o formato.
2. **O "Detalhes" do `CLAUDE.md` virou "O que a lista não diz"**, com cinco itens, em vez de dobrar o detalhe para
   dentro das regras numeradas: as 10 regras ficam iguais, palavra por palavra, porque o revisor e o auditor as
   conferem pelo número.
3. **Uma frase de worktree no `CLAUDE.md`** (Quem trabalha aqui), apontando para o `docs/papeis.md`, porque a decisão
   16 diz que ela se reflete no `CLAUDE.md` e os subagentes leem o `CLAUDE.md` inteiro.
4. **"Falta o teste na tela" no `/release`** cobre também a tela pendente dita de outro jeito ("falta o olho do
   Guilherme", como na L.21): no roadmap de hoje, nenhuma caixa usa a frase literal.
5. **O `releases/latest` pelo `gh release view` sem a tag**, que é o que esse endpoint devolve, em vez de `gh api`.
   O app não lê o `latest`: lê a lista `/releases?per_page=20` (`AppLinks`), e a conferência do passo 7 mostra
   também que a tag nova não é rascunho nem pré-lançamento.

## Pendências e fora do escopo

- O `CLAUDE.md` (Como o trabalho anda) ainda diz que a opção "Automatically delete head branches" foi "ligada pelo
  Guilherme em 18/11". É o combinado e não mudou aqui; se a conferência da decisão 20 achar a opção desligada, a
  frase muda num `/ajuste`.
- O `CLAUDE.md` (Licença) diz que a ativação real é com a doação do Guilherme e tem o apoiador manual como
  alternativa; a decisão 8 põe a L.3 com o apoiador manual. O `/release` segue a decisão 8; a frase do `CLAUDE.md`
  é combinado e não mudou aqui.
- Feito no segundo commit, a pedido do Orquestrador: o `.github/pull_request_template.md` traz as quatro variáveis
  (com o `PITWALL_UPDATE_URL`), o VS Code e quem roda a tela; em Portões, o hash do revisor e a lista dos commits
  depois do veredito.
- **Para o Guilherme (a revisão 1 achou):** o `core.hooksPath` deste PC é absoluto
  (`...\pitwall-hud\.githooks`), mas a linha 2 do `.githooks/pre-push` e o `CLAUDE.md` › Repositórios dizem
  `git config core.hooksPath .githooks`, que é relativo. Não mudei nenhum dos dois: a pergunta "o caminho absoluto
  foi de propósito?" é dele. Com o absoluto, todo worktree usa a cópia da pasta principal, na `main`, e uma mudança
  nela, mesmo sem commit, vale para todos.
- **Recomendação ao Guilherme (a revisão 1 achou):** o `.claude/settings.local.json` não tem `C:/Users/guidc/pw-wt`
  em `additionalDirectories`, então os agentes trabalham nos worktrees fora das pastas da sessão. É trava dele;
  nenhum agente mexe.
- Nada para reinstalar: o `.claude/hooks/guard.sh` não mudou, e o comentário novo do `pre-push` chega à pasta
  principal no merge e no `git pull` (só o comentário mudou; a trava é a mesma).

## Revisão 1 (não aprovada: 1 BLOQUEIA, 7 DEVE, 5 NIT), corrigida no terceiro commit

- **BLOQUEIA 1, o `pre-push`.** O texto dizia que o `core.hooksPath` é relativo e que cada worktree roda a sua cópia.
  Neste PC ele é absoluto (pasta principal) e não há `worktreeConfig`: todo push roda a cópia da pasta principal,
  na `main`. Corrigido no `docs/papeis.md` (camada 4, com o texto do Orquestrador e o risco da cópia da pasta
  principal mudada sem commit), no comentário do `pre-push` e nesta nota; a divergência com a linha 2 do `pre-push`
  e o `CLAUDE.md` › Repositórios ficou para o Guilherme (Pendências).
- **DEVE 2.** Push e PR saem da sessão, sem `-C` (o `ask` `Bash(git push *)` só casa sem `-C`), com
  `gh pr create --head <branch> --base main`: no `/etapa` (passos 3 e 7), no `docs/papeis.md` e no `CLAUDE.md`
  (Quem trabalha aqui).
- **DEVE 3.** Caminho relativo roda na `main` da sessão: o `<wt>` no `ensure-bom.ps1` e no build, testes e format do
  `desenvolvedor.md`, no build e testes do `revisor.md` (e o `/etapa` passa o worktree ao revisor), na conferência do
  passo 4 do `/ajuste`; o mesmo no `testador.md`, com `../pitwall-hud-teste`.
- **DEVE 4.** O `escritor.md` escreve no worktree do pedido, e sem ele para e pergunta; o `/release` cria o
  worktree `etapa/release-<versão>` no passo 2 novo, antes dos agentes, e o passa ao escritor e ao desenvolvedor.
- **DEVE 5 e NIT 9, o `/release`.** O "PARE" e o "FALHOU" só imprimiam, e o bloco colado de uma vez criava a tag e
  publicava mesmo assim. Agora são três blocos, colados um por vez: A (árvore, publish, smoke, SHA-256, tag e
  rascunho; a tag, o push dela e o `--draft` só com `$okArvore`, `$okPublish`, `$okSmoke` e `$okSha`), B (só o
  `--draft=false`) e C (baixar e comparar, exigindo um hash de 64 dígitos do bloco A, e o `releases/latest`). As
  variáveis começam zeradas no bloco A, o `.sha256` é lido por `"$(...)".Trim()` e as notas só com `Test-Path`, para
  nada velho passar. O comparador, com as linhas exatas da skill, foi testado com arquivos falsos no scratchpad, na
  mesma sessão: sem nada, só o `.exe`, `.sha256` vazio, sem o `.exe`, notas sem arquivo, com hash errado e com dois
  hashes, `.exe` trocado deram FALHOU; só "tudo certo" e "o `.exe` de volta depois de apagado" deram OK. A leitura
  do smoke (`processo vivo …: True`) foi testada com uma saída falsa de cada jeito.
- **DEVE 6.** A regra dos portões passou a "tudo que não for só `docs/` ou só roteiro de `tools/qa` volta ao revisor
  e ao testador", no `docs/papeis.md`, no `/etapa` e no template do PR.
- **DEVE 7.** O VS Code "pode ser minimizado antes e é restaurado no fim", como no `CLAUDE.md`: no `docs/papeis.md`,
  no `/etapa`, no template e, agora que é ele quem roda a tela, no `testador.md`.
- **DEVE 8.** `CLAUDE.md` (Como o trabalho anda): `git -C <wt> merge main`.
- **NITs.** O `git worktree add` pergunta, e isso é avisado no `/etapa`, no `/ajuste` e no `/release`; o
  `git worktree remove` que recusa por arquivo não rastreado nunca leva `--force` sem perguntar; os caminhos vão
  entre aspas e com `/`; a recomendação do `additionalDirectories` está nas Pendências; o roteiro do `testador.md`
  diz quem faz cada passo (os roteiros, ele, com o "pode rodar"; o olho, o Guilherme).
- Conferido de novo: nenhum combinado do `CLAUDE.md` mudou; o `CLAUDE.md` ganhou a exceção do push e do PR na frase
  dos worktrees e o `-C <wt>` no `git merge main` do diário.

## Revisão 2 (aprovada)
- NIT 1, corrigido no quarto commit: o bloco B do `/release` só publica com `$okArvore`, `$okPublish`, `$okSmoke` e
  `$okSha` da mesma janela; sem eles, "PARE: o bloco A não passou nesta janela", e um rascunho antigo não é publicado.
  O NIT 2 (o cabeçalho do `pre-push`) espera a resposta do Guilherme sobre o `core.hooksPath`.
- Depois do testador (PASSOU SEM A TELA no `54f0d52`), o `testador.md` ficou mais claro, sem mudar regra: o caminho
  absoluto do `pitwall-hud-teste` ao lado do relativo, as barras por ferramenta, o "pode rodar" em itens e, sem ele
  escrito ou com pedido ambíguo, perguntar ao Orquestrador.

## Build e testes
No worktree, no commit desta nota: `dotnet build PitWallHUD.sln` com 0 avisos e 0 erros; `dotnet test PitWallHUD.sln`
com 1.849 aprovados e 0 falhas (Core 557, Overlays 425, App 326, Settings 292, Connectors.IRacing 118, Online 82,
Licensing 38, Recording 11); `dotnet format --verify-no-changes` sem mudanças (não há C# no diff). Nenhum teste lê o
texto do `CLAUDE.md`, dos agentes ou das skills: os testes só usam o `CLAUDE.md` para achar a raiz do repositório.
