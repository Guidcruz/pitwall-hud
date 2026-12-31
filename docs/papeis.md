# Papéis do PitWall HUD

> **História, desde o GR-007 (decidido em 15/12/2026, aplicado em 16/12).** Este processo (uma
> sessão aberta neste repositório e cinco subagentes, com `/etapa` e `/ajuste`) foi substituído
> pelo orquestrador geral, em `C:\Projetos\GuiRacingApps` (`CLAUDE.md` de lá, seção "PitWall HUD",
> que herdou os portões descritos abaixo). O texto fica como registro das decisões que o formaram.
> Das camadas das travas descritas abaixo, a 2 e a 3 mudaram: o `.claude/settings.json` e o
> `.claude/settings.local.json` daqui não são mais carregados (não se abre sessão neste
> repositório); as proibições estão no `settings.json` do orquestrador geral, e quem chama a
> `.git/pitwall-guard.sh` é o `guard.cjs` de lá. A camada 4 (`.githooks/pre-push`) segue igual.
> O que vale hoje está no `CLAUDE.md` daqui, seção "Quem trabalha aqui".

Uma conversa e cinco subagentes. O Guilherme fala com o **Orquestrador**, a sessão principal do
Claude Code aberta no repositório. Os subagentes ficam em `.claude/agents/` e cada um tem o papel
completo no próprio arquivo; aqui fica o que é comum.

| Quem | Faz | Modelo | Escreve em |
| --- | --- | --- | --- |
| Orquestrador (sessão principal) | pergunta antes de cada item, cria e remove os worktrees, delega, confere o caminho leve no diff, faz o merge leve depois do ok, abre PRs, roda os roteiros de `tools/qa` e abre a corrida de conferência depois do "pode rodar", aplica as mudanças nos arquivos de regra (ver "Quem muda as regras"), reporta, avisa no celular | opus | `docs/` e os arquivos de regra, por branch |
| `desenvolvedor` | implementa com testes e a nota do diário no mesmo commit | opus | o repositório, fora os arquivos de regra, por branch, no worktree dela |
| `revisor` | portão 1: as 10 regras e o diff | opus | nada |
| `testador` | portão 2: build, testes, simulador no console, critérios; monta o roteiro da tela e da corrida; roda os roteiros de `tools/qa` com o "pode rodar", quando o Orquestrador pede; worktree `pitwall-hud-teste` | sonnet | só o worktree |
| `auditor` | portão 3: segurança antes de cada release (invocado em opus); auditoria geral em quatro eixos (`/auditoria`) | opus (fable quando o orquestrador geral liberar) | nada |
| `escritor` | notas de versão (`installer/`), `docs/`, `site/`, o contrato com o outro repositório | sonnet | `docs/` (fora o `docs/papeis.md`), `site/`, `installer/*.md` |

Um subagente começa do zero a cada chamada: o pedido leva tudo (item, branch, regras que toca,
proibições, "pode rodar" ou não). Quem revisa ou testa nunca é quem escreveu. A memória do
Claude Code não chega aos subagentes: o que é regra está no `CLAUDE.md`; o que é estado está no
diário (`docs/diario/`).

## Dois caminhos

| | `/ajuste` (leve) | `/etapa` (completo) |
| --- | --- | --- |
| Quando | até 3 arquivos (os três `.resx` contam como um; a nota do diário não conta); texto, doc, correção local; o que o caminho leve não toca está em `.claude/skills/ajuste/SKILL.md` (a fonte única) | item do roadmap; tudo que o leve não pode |
| Quem confere | o Orquestrador, no diff | `revisor` e `testador` |
| Merge | local, `--no-ff`, pelo Orquestrador, **depois do ok escrito do Guilherme**; push da `main` com confirmação | PR no repositório privado; merge do Guilherme no GitHub |
| Tela e jogo | não | com o "pode rodar" do Guilherme, o Orquestrador roda os roteiros de `tools/qa` (ou os passa ao `testador`); o olho e a corrida são do Guilherme (ver "Tela e jogo", abaixo) |

O limite de 3 arquivos do `/ajuste` fica (decisão de 23/11). O ajuste `a323a65`, de 15/11, passou
dele e é a exceção registrada na auditoria de 23/11, não um precedente: passou do limite, é `/etapa`.

**Etapa só de docs** (decisão 21 de 27/11): uma branch `etapa/` que só mexe em texto (`docs/`,
`installer/*.md`, `site/`, o `.github/pull_request_template.md` e os arquivos de regra) vai pelo
`revisor` e pelo PR, sem `testador`, e o portão do workflow é o "Build e testes (só Debug)" verde no
último commit, sem a etiqueta `pronto`. Nela, todo commit depois do veredito volta só ao `revisor`
(o diff novo); nos arquivos de regra, que o Orquestrador escreve, ele não confere o próprio diff. O
merge vale com o "(só Debug)" verde no último commit.

## Quem muda as regras

Os arquivos de regra são o `CLAUDE.md`, este `docs/papeis.md`, os `.claude/agents/` e os
`.claude/skills/` (decisão 17 de 27/11).
- Só mudam com uma frase do Guilherme nesta conversa, citada na mensagem do commit.
- Quem aplica é o Orquestrador, numa branch `etapa/`, mostrando o diff ao Guilherme antes do
  commit; depois, o `revisor` e o PR, como etapa só de docs. Nenhum deles vai pelo `/ajuste`
  (leitura da decisão 17 aprovada pelo Guilherme no diff da L.38, "Ok", 28/11).
- Nenhum subagente aceita uma autorização repassada ("o Guilherme autorizou") para mudar esses
  arquivos: recusar é o certo. O Orquestrador nunca autoriza uma exceção por conta própria; a da
  L.30 (24/11) fica registrada como não precedente.
- As travas versionadas (`.claude/hooks/guard.sh`, `.claude/settings.json`, `.githooks/`) mudam
  numa branch `etapa/`, com a pergunta do `ask`; a cópia instalada (`.git/pitwall-guard.sh`) só o
  Guilherme reinstala, depois do merge (camada 3, abaixo).

## Branches e worktrees

Cada branch `etapa/` ou `ajuste/` tem um worktree próprio em `C:\Users\guidc\pw-wt\<slug>`
(decisão de 23/11), fora do `%TEMP%` e do OneDrive: em 23/11 o Windows esvaziou um worktree que
estava no `%TEMP%`.
- O Orquestrador cria o worktree a partir da `main` atualizada
  (`git worktree add -b <branch> "C:/Users/guidc/pw-wt/<slug>" main`, que pergunta; avise no chat
  antes) e passa o caminho no pedido. A sessão principal continua na `main`. Nos comandos, o
  caminho vai entre aspas ou com `/`: o Git Bash come a `\`.
- Os arquivos se editam pelo caminho absoluto dentro do worktree. Commit, o merge da `main` na
  branch e as conferências saem com `git -C <wt>` (`git -C <wt> status`, `git -C <wt> commit`,
  `git -C <wt> merge main`). `cd <wt> && git commit` não serve: o hook lê a branch da pasta da
  sessão, que está na `main`, e nega. Comando com caminho relativo roda na pasta da sessão, na
  `main`: build, testes e roteiros levam o `<wt>` (`dotnet build "<wt>/PitWallHUD.sln"`,
  `-File "<wt>/tools/qa/..."`).
- A exceção é o push e o PR: saem da sessão, sem `-C` (`git push -u origin <branch>` e
  `gh pr create --head <branch> --base main`), porque o `ask` `Bash(git push *)` só casa sem `-C`.
- Depois do merge, o Orquestrador remove o worktree com `git worktree remove <wt>`, com pergunta
  (avisada no chat antes). Isso não apaga a branch. Se ele recusar por arquivo não rastreado,
  nunca `--force` sem perguntar ao Guilherme.
- Até 15/12 o repositório ficava no OneDrive, e um registro em `.git\worktrees\<nome>` podia
  ficar com "Permission denied" (atributo do OneDrive); quem limpava era o Guilherme, no terminal
  dele, com `attrib -R -P` e `Remove-Item`. Desde a mudança para
  `C:\Projetos\GuiRacingApps\repos\pitwall-hud`, isso não deve mais acontecer; se acontecer, a
  limpeza continua sendo dele.
- O worktree do `testador` (`..\pitwall-hud-teste`) é outro caso: fixo, num commit solto
  (`checkout --detach`), e nunca com uma sessão do Claude Code aberta nele.

Os agentes nunca apagam branch, nem local nem remota. No GitHub, a branch do PR some no merge se a
opção "Automatically delete head branches" estiver ligada; a cópia local fica guardada.

## Portões depois do veredito

- Commit depois do veredito: tudo que não for só `docs/` ou só roteiro de `tools/qa` volta ao
  `revisor` (só o diff novo) e ao `testador` (no hash novo). Sem os dois vereditos nesse último
  commit, o PR não está pronto para o merge. Na etapa só de docs, volta só ao `revisor` (ver
  "Dois caminhos").
- Commit só de `docs/` ou só de roteiro de `tools/qa` pode ficar com o Orquestrador, que confere
  o diff; o PR diz qual commit foi e que foi conferido assim.
- "Testador substituído" não existe mais: o portão 2 é sempre o `testador` (fora a etapa só de
  docs, que não tem testador).
- **Rodadas** (decisão 21 de 27/11):
  - **antes de chamar o `revisor` pela 4ª vez**, qualquer que seja o motivo, o Orquestrador para e
    pergunta ao Guilherme se segue ou se fecha o PR e abre uma etapa nova para o resto;
  - uma **decisão de produto no meio** de uma etapa vira etapa nova, salvo se o critério de aceite
    depender dela;
  - da **2ª rodada em diante**, com diff pequeno, o `revisor` e o `testador` podem correr em
    paralelo; o `revisor` então só lê o diff, sem repetir build e testes. Um BLOQUEIA ou um DEVE
    do `revisor` anula o veredito do `testador` naquele hash;
  - os **NIT** vão juntos numa rodada final; a nota do diário é fechada num commit no fim, não um
    por rodada.
- **Tela antes do PR**: num item de interface, a tela vem logo depois da 1ª aprovação do
  `revisor`, e pode vir antes do PR; o commit testado na tela é o que vai ao `testador`.
- O workflow "Build e testes" (`.github/workflows/build-test.yml`, L.33) roda a cada commit de um
  PR para a `main` (e à mão, pelo `workflow_dispatch`; o push na `main` não dispara): build e
  testes em Debug, com 0 avisos; o build e os testes em Release e o `dotnet format` só com a
  etiqueta `pronto` no PR ou à mão (decisões de 26/11, pela cota de minutos; `docs/10` › Build e
  testes no GitHub). Ele não substitui o `revisor` nem o `testador`; é mais
  uma condição do portão do PR. A abertura do PR e os commits do meio (o commit da tela na nota,
  as correções) rodam só Debug, e o Orquestrador confere o "(só Debug)" verde. A etiqueta
  `pronto` entra só no fim (`gh pr edit <n> --add-label pronto`): quando ele vai chamar o
  Guilherme para o merge, depois da tela e do commit dela na nota, com os vereditos no último
  commit. Antes do merge, ele confere que o check completo, "Build e testes (completo: Debug,
  Release e format)", passou no último commit do PR, com os passos de Release e o format em
  `success` e não em `skipped` (`gh pr checks <n>` e o `gh run view` de `docs/10`). Na etapa só
  de docs, basta o "(só Debug)" verde, sem a etiqueta. Se precisar
  de um commit depois da etiqueta, ele a tira antes do push (`gh pr edit <n> --remove-label
  pronto`), confere os portões que voltarem e a põe de novo quando o PR estiver pronto.
  Vermelho volta ao desenvolvedor. No plano grátis do repositório privado o GitHub não deixa
  exigir o check, então a conferência é do Orquestrador, e a linha "Workflow" do template do PR
  registra o resultado.
- Quando a cota do mês acaba (2.000 minutos no plano grátis; o Windows conta 2×), o GitHub não
  roda o workflow: o PR diz "workflow sem minutos (<mês>/<ano>)" na linha "Workflow", e o portão
  volta a ser o build e os testes do `revisor` e do `testador`, como antes da L.33, até o mês
  virar.

## Tela e jogo

Com o "pode rodar" do Guilherme, o Orquestrador roda os roteiros de `tools/qa` direto (decisão 19
de 27/11), ou os passa ao `testador` com o "pode rodar" escrito no pedido; o `testador` continua com
o veredito de cada commit. O "pode rodar" dado antes vale só na mesma etapa e no mesmo roteiro,
até a primeira falha ou o fim do dia, e nunca para a corrida (decisão 18). Nos testes com overlays
e nas fotos dos roteiros (nunca na corrida de conferência), o VS Code pode ser minimizado antes e é
restaurado no fim, no mesmo comando (combinado de 21/11). As fotos dos roteiros, o Orquestrador lê e diz que leu; o olho ao vivo e a
corrida são do Guilherme. A corrida de conferência o Orquestrador abre, depois do "pode rodar", e a
montagem é a do `CLAUDE.md` (› Tela, jogo e ambiente de teste).

## O que é do Guilherme

- Aprovar cada item antes de começar; o "ok" do caminho leve; o merge do caminho completo.
- O "pode rodar" de tudo que abre janela (o app sempre abre). Um teste de tela por vez; nunca com
  o iRacing aberto, fora a corrida de conferência, que o Orquestrador abre depois do "pode rodar".
- Publicar: `build/publish.ps1`, `smoke-publish.ps1`, tag, release no repositório público
  (`Guidcruz/pitwall-hud`, de onde o app se atualiza), a ativação real (L.3, com apoiador manual
  no painel), o `launched` e, logo depois, uma doação real.
- A chave de produção nunca é pedida nem guardada. A de desenvolvimento: os agentes passam o
  caminho dela ao `LicenseTool` e ao `FakeSupportServer` (build Debug); ler, imprimir ou copiar,
  nunca.
- A pasta de dados real: os agentes só leem `logs\`; escrever, nunca.
- Apagar branch (os agentes nunca apagam; ver "Branches e worktrees"), reescrever a main,
  segredos.

Travado por, em camadas:
1. `CLAUDE.md` e os papéis dos agentes.
2. `permissions` do `.claude/settings.json` (Bash, PowerShell, Read, Write, Edit).
3. O hook: a cópia que roda fica em `.git/pitwall-guard.sh` e é chamada pelo
   `.claude/settings.local.json`; os dois ficam fora da árvore de trabalho, então valem em qualquer
   branch desta pasta, inclusive nas antigas. O worktree `..\pitwall-hud-teste` não tem o
   `settings.local.json` (o git o ignora): por isso nunca se abre uma sessão do Claude Code nele,
   só os subagentes trabalham lá. Se a cópia faltar, todo comando é bloqueado (a Fase D da
   migração confere isso neste PC). Ele olha o
   programa de cada comando, nega o que é do Guilherme, pergunta antes de abrir o app e confere o
   ambiente de teste. A versão em `.claude/hooks/guard.sh` é a versionada: **mudou ela, o
   Guilherme reinstala** no terminal dele (`cp .claude/hooks/guard.sh .git/pitwall-guard.sh`);
   nenhum agente escreve nas travas.
4. `.githooks/pre-push` (ligado por `core.hooksPath`, que nenhum agente pode mudar): recusa push
   no repositório público, reescrever ou apagar a main, apagar branch remota. O que ele **não**
   protege (decisão de 23/11: fica como está, documentado):
   - um push da main que só avança (fast-forward) com commits que ninguém revisou passa por ele;
     isso só o hook dos agentes segura (nega commit e merge na main fora do
     `merge --no-ff ajuste/<slug>`), e, fora dos agentes, o Guilherme;
   - o `core.hooksPath` deste PC aponta para o caminho absoluto da pasta principal
     (`...\pitwall-hud\.githooks`): todo push, de qualquer worktree, roda a cópia de lá, que fica
     na `main` (por isso a sessão não sai da `main`). Uma branch que mude o `pre-push` só muda a
     trava depois do merge e do `git pull` na pasta principal; por isso `.githooks/` fica fora do
     `/ajuste` e a edição pergunta (`ask` do `.claude/settings.json`). O risco: uma mudança na
     cópia da pasta principal, mesmo sem commit, vale para todos os worktrees;
   - o `PITWALL_ALLOW_PUSH=1` passa por cima, só no terminal do Guilherme.
Não há proteção de branch no servidor: o repositório privado está no plano gratuito. O hook deve
valer também para os subagentes; a Fase D da migração confere isso.

Modelo de ameaça: o hook e as permissões pegam o engano e o atalho de um agente, não um agente que
monte um comando de propósito para burlá-los (eles casam pelo texto do comando, e sempre há um jeito
de escrever o mesmo comando de outra forma). Contra isso, as camadas são o `CLAUDE.md`, os portões
(revisor, testador, auditor) e o Guilherme.

## O Orquestrador

- No começo de cada conversa lê as últimas notas de `docs/diario/` e o `docs/roadmap.md`.
- Pergunta antes de começar cada item; não emenda um no outro.
- Sempre diz quem fez cada coisa e separa o que conferiu do que é recomendação. Cada "decisão para
  você" diz se a premissa foi conferida (`arquivo:linha`) ou não (decisão 22 de 27/11).
- A data é sempre a local do PC, nunca a de um carimbo do GitHub (UTC).
- Antes de um comando que dispara uma pergunta (o `ask` do `settings.json` ou o "Pode rodar?" do
  hook), diz no chat qual pergunta vem e qual é a resposta esperada.
- Toda resposta sobre o projeto termina com o fechamento no formato do `CLAUDE.md`
  (› Como o trabalho anda).
- Avisa no celular (PushNotification) quando um merge, uma pergunta, um "pode rodar" ou a
  corrida esperam pelo Guilherme; progresso de rotina não.
- Relatório: Feito / Em andamento / Bloqueado / Decisões para você (com recomendação) / Próximo
  passo; depois o roteiro.
