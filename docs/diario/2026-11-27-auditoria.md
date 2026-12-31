# Auditoria geral de 2026-11-27

_Andamento (2026-11-27)_

## Estado final
- Auditoria geral da 0.1.0 em 4 eixos (planejamento, processo, código e qualidade), invocações separadas, sobre a main `68ca1e7` (155 commits, 13 merges: #47 a #58 e o ajuste do site `8cf8d7d`). O `simracing-tools-web` não foi liberado.
- Veredito: os documentos batem com o que foi feito, o código não tem bloqueio (as 10 regras respeitadas, fora a leitura literal da regra 1) e os testes são sólidos; o que não fecha é o **caminho da release** e a **medição**.
- Os achados altos: a L.4 adiada sem registro (o `/release` a exige e o app já abre `guiracing.app/termos/`, que não existe); sete caixas `[x]` com cerca de 25 itens "para o olho"; a regra 6 não provada no jogo com o código de hoje (última medição completa em 14/11); o publish assinado e a atualização de verdade nunca rodaram.
- Achado extra: a medição prévia da L.35 (27/11) mediu o binário Release de 15/11, que recusou o perfil de hoje e abriu só o Standings; o resultado (1,81 % e 44 MB) foi descartado. Nada falou com a produção.
- O Guilherme respondeu "Recomendado" às 34 decisões em 27/11 (as 1 a 24 depois de uma primeira lista, as 25 a 34 depois do eixo qualidade).
- Antes da corrida: `race-launch.ps1` e `perf.ps1` compilam antes e provam o que mediram; meta de RAM pela média, com PASSOU/FALHOU; comando fixo da L.35; nota da L.1 com os itens do perfil padrão na S2 (decisões 1 a 5, 25, 26, 28, 29).
- Caminho da release: L.4 antes da L.7; lista única "para o olho"; `/release` aceita "dispensado" e "a conferir nas notas", ganha instalar o publicado e ver "em dia"; doação real logo depois do "lançado" (6 a 11, 27, 32).
- Código: exceção da regra 1 registrada (mover para o Core depois da 0.1.0); `set-scale.ps1` e URLs de teste endurecidos; quatro pendências antes da 0.1.0, o resto depois (13 a 16, 30, 31, 33).
- Processo: arquivos de regra só com a frase do Guilherme citada no commit, e o `CLAUDE.md` sai do `/ajuste`; "pode rodar" antecipado com limite; o Orquestrador roda os roteiros; freio na 4ª rodada; datas locais (17 a 22, 24).
- A seguir: L.37 (preparar a corrida e a medição), as duas branches guardadas, L.38 (processo), L.39 (limpeza de código), L.40 (arrasto à esquerda), L.41 (ensaio do publish e da atualização), L.42 (lista do olho e L.4), a corrida (L.1) e o `/release`. O ajuste de docs da decisão 12 vai numa etapa própria.

## Do que se trata
Auditoria geral em 4 eixos, cada um numa invocação do auditor, sobre a main `68ca1e7`. Período coberto: `2049ea9..68ca1e7`, 155 commits e 13 merges. A anterior foi a de 23/11 ([nota](2026-11-23-auditoria.md)). As decisões são do Guilherme, em 27/11/2026, nesta conversa, com "Recomendado" às 34.

## Achados

### Planejamento (P): os documentos batem com o feito; o caminho da release não fecha
- P1 alta: a L.4 "adiada" sem registro; o `/release` a exige feita; o app já abre `guiracing.app/termos/` (`AppLinks.cs:44-52`), que não existe; o `site/README.md` está velho (decisão 6).
- P2 alta: sete caixas `[x]` (L.21, L.25, L.29, L.30, L.31, L.32, L.36) com "fica para o olho do Guilherme", cerca de 25 itens; o `/release` trata isso como tela pendente (decisão 7).
- P3 alta: a nota da L.1 manda conferir na S1 ("tudo ligado") itens que precisam do perfil padrão (Radar "com carro chegando", gap com 1 casa, perfil de fábrica, escala e posições de perfil novo); a linha 41 fala do "Sempre no carro", que acabou na L.19; remissões a "Dúvidas", que não existe; a S2 sem treino (decisão 2).
- P4 alta: a regra 6 nunca provada no jogo depois da correção do `SessionInfo`; sem plano para grid abaixo de 30 ou resultado acima da meta (decisão 3).
- P5 média: datas "28/11" escritas em 27/11 (UTC) nas duas branches guardadas (decisões 2 e 22).
- P6 média: as duas branches não precisam esperar a corrida; a main tem a L.12 com a regra dos 115 % sem marca (decisões 11 e 12).
- P7 média: passos manuais (ativação por arquivo, importar, "Alterar pasta", diagnóstico pela caixa Salvar), instalador e "em dia" sem dono no caminho da release (decisão 8).
- P8 média: o `/release` exige "nenhum falta conferir no jogo", mas alguns ficam abertos por decisão (decisão 8).
- P9 média: a L.3 com apoiador manual não passa pelo Ko-fi, webhook e e-mail; o `CLAUDE.md` › Licença ainda põe a doação primeiro (decisão 9).
- P10 média: a atualização de verdade só seria vista na 0.2.0 (decisão 27).
- P11 média: caixa L.33 `[x]` com dois "Falta conferir" e um "A decidir" (decisão 12).
- P12 média: o que vai ao `simracing-tools-web` (`docs/12`, tabela, "menos de 1 % de CPU") sem caixa (decisão 12).
- P13 média: checklist do `docs/10` sem registro do que passou para a 0.1.0 (decisão 12).
- P14 a P20 baixa: L.34 ainda diz "Em andamento"; `roadmap.md:161` com "decisão pendente" já resolvida; "nome provisório" no `docs/00`; `CLAUDE.md:103` sobre "Automatically delete head branches" contradiz a decisão 20 de 23/11; o combinado do `set-scale` fora do `decisoes.md`; mockups com 115 %; quinze worktrees antigos em `%TEMP%` (decisões 12 e 23).

### Processo (R)
- R1 alta: não está escrito quem muda os arquivos de regra (`CLAUDE.md`, `papeis.md`, agentes, skills); três práticas em quatro dias (L.30 com "exceção autorizada pelo Orquestrador"; 26/11 "pelo Guilherme"; 27/11 o desenvolvedor recusou e o Orquestrador aplicou no `179cbd5`) (decisão 17).
- R2 alta: a tela na L.34: o Orquestrador rodou os roteiros (não o testador), houve "pode rodar" antecipado e em bloco, e o Orquestrador olhou as fotos; o texto diz outra coisa (`papeis.md`, `etapa/SKILL.md`, `testador.md`, template do PR, `CLAUDE.md`) (decisões 18 e 19).
- R3 alta: trava instalada × versionada a verificar (o `guard.sh` mudou nos #47 e #51, sem registro de reinstalação) (decisão 20).
- R4 alta: datas em UTC nas duas branches abertas (decisão 22).
- R5 média: custo da L.34 (11 rodadas, 43 commits, escopo crescendo com decisões de produto; o freio da "terceira rodada" nunca dispara) (decisão 21).
- R6 média: revisor e testador em paralelo não estão escritos (decisão 21).
- R7 média: a ordem do `/etapa` (PR antes da tela) não é a praticada (decisão 21).
- R8 média: o Orquestrador repassa premissa sem conferir (a decisão 5 da L.1) (decisão 22).
- R9 média: etapa só de docs sem caminho próprio; o `/release` ficou atrás (rascunho das notas antes) (decisões 21 e 32).
- R10 média: a montagem da corrida no `CLAUDE.md` sem a cópia das gravações para `pw-gravacoes` (só no `docs/10`) (decisão 4).
- R11 média: 14 worktrees antigos em `%TEMP%` (decisão 23).
- R12 média: notas viraram registro de rodadas (a da L.34 com 606 linhas) (decisão 22, "Estado final").
- R13 baixa: a pasta `PitWallHUD-release` fora do `settings.json` e do `SECRET_RE` do `guard.sh`; `test-guard.sh` sem registro nem CI; o hook não cobra a linha "Ok do Guilherme" (decisão 24).

### Código (C): nada bloqueia
- C1 média: regra 1: `PlacementMath`, `SnapMath`, `ScreenList.Thumbnails` e `WindowSizes` fora do Core sem exceção registrada; `PixelRect` e `ScreenRect` duplicados (decisão 13).
- C2 média: `MoveBodyTo` com a tela escalada à esquerda (ou acima) de uma a 100 %: pode piscar no arrasto; o comentário de `PlacementMath.cs:76-77` diz mais do que o código garante (decisão 5).
- C3 baixa: `set-scale.ps1`: retorno do `SetProcessDpiAwarenessContext` descartado; não recusa com o app aberto; supõe volta a 100 %; o hook faz a pergunta genérica (decisão 14).
- C4 baixa: busca da janela do jogo guardada por 5 s: relógio sem injeção; o `docs/01:315` não tem o quarto momento (decisão 16).
- C5 baixa: `UpdateService.cs:289-292`: erro de disco deixa o estado em "Baixando" (decisão 16).
- C6 baixa: código morto no `UpdateClient` (`VerifyInstaller`, `Matches` só por SHA-256) (decisão 16).
- C7 baixa: `OverlayWindow` não sai do `OverlayGuard.FailingChanged` (decisão 16).
- C8 a C12 baixa: `Monitors.All()` a cada movimento do mouse no modo edição e a cada `SizeChanged`; sobras de conta no `FuelPresenter` (linhas 172, 248, 272); duplicações da L.34 (`WindowSizing` redeclara `RECT`/`SetWindowPos`; `OnKeyDown` duplicado); arquivos grandes crescendo (`OverlayConfigViewModel`, 816 linhas); erros fora do `try` na telemetria (`TelemetryService.cs:148-155`; `UseReplayAsync` sem log) (decisão 16: depois da 0.1.0).
- C13 baixa: `PITWALL_API_URL` e `PITWALL_UPDATE_URL` valem no Release sem exigir HTTPS (decisão 15).
- C14 a C16 info: xunit 2.9.3 "Legacy"; comentário "Ctrl+Shift+1…8"; cópia do `CLAUDE.md` desatualizada no contexto do auditor.

### Qualidade (Q): testes sólidos; o risco está na medição e no publish/atualização
- Q1 alta: a regra 6 não provada no código de hoje (última medição completa em 14/11, 439 commits antes); `perf.ps1` sem veredito; a meta de RAM sem dizer média ou máxima; a L.35 sem comando fixo (decisões 1, 25 e 26).
- Q2 alta: o publish assinado e a instalação de atualização real nunca rodaram (último publish em 24/10, sem `.sig`) (decisão 27).
- Q3 média: o teto de alocação em teste cobre a menor parte (o redesenho de Standings, Relative e Inputs sem teto; `SnapshotAllocationTests` sem `EnsureExactCounter`) (decisão 31).
- Q4 média: a nota da L.1 sem extras de apoiador no jogo, sons, atalhos com o jogo em foco, troca por carro, posição após o pit, opacidade (decisão 29).
- Q5 média: `docs/05` §5.9 diz "stint laranja a 85 %", que não existe no código; o "pneu laranja ≥ 30 voltas (configurável)" é fixo no overlay, fora do Core, sem teste (decisão 30).
- Q6 média: o CI não testa a main; o `/release` não pede (decisão 32).
- Q7 média: nenhuma gravação real guardada (decisão 34).
- Q8 baixa: 8 itens do checklist sem roteiro (opacidade, rede em execução, instalador, teclado, as quatro variáveis nos roteiros).
- Q9 baixa: fragilidade residual (`AllocationProbeTests`, `SessionInfoCacheTests:314-331`, `IRacingConnectorTests` com 5 s, `RedactorTests`) (decisão 33).
- Q10 baixa: textos desatualizados (`tools/qa/README.md:168`, scripts fora da tabela, roadmap L.33, comentário de 584 testes no `build-test.yml`) (decisão 12).

### Achado extra: a medição prévia da L.35 (27/11)
O `perf.ps1` rodou na pasta principal sem compilar e mediu o binário Release de 15/11, que recusou em silêncio o perfil de hoje (formato do "Mostrar em" da v5) e abriu o padrão (só o Standings). O resultado (1,81 % de um núcleo, 44 MB) foi descartado. O `race-launch.ps1` tem o mesmo risco. Nada falou com a produção (o binário de 15/11 já respeitava as quatro variáveis). Origem da decisão 1.

## As 34 decisões
Todas "Recomendado", do Guilherme, em 27/11/2026. Estão também no `docs/decisoes.md`.

**A. Antes da corrida**
1. `race-launch.ps1` e `perf.ps1` compilam antes de rodar; o `perf.ps1` mostra o commit e a data do binário, falha se houver `.bad` e conta os overlays visíveis; no app, `[WRN]` quando o `JsonStore` grava um `.bad`.
2. Nota da L.1: itens do perfil padrão para a S2; S2 com treino; corrigir a linha 41 e as remissões; datas para 27/11 aqui e nas notas da versão.
3. Regra 6 no jogo: grid da S1 abaixo de 30 vale a S2 com a IA (30 ou mais e "tudo ligado"); acima de 80 MB ou 10 %, corrige e mede de novo, não lança fora da meta.
4. Linha no `CLAUDE.md`: copiar as gravações para `C:\Users\guidc\pw-gravacoes\` antes de apagar a pasta temporária.
5. Testar o arrasto com a 1920×1080 à esquerda da 2K a 150 % antes da 0.1.0.

**B. O caminho da release**
6. L.4 (Termos e e-mail) no ar antes da L.7; registrada como adiada, mas antes da release.
7. Os cerca de 25 itens "para o olho" numa lista única; o Guilherme olha numa sessão sem jogo ou dispensa por escrito.
8. O `/release` aceita "dispensado" e "a conferir nas notas da versão" como fechados, e ganha o passo instalar o publicado, ver "em dia" e desinstalar (com os 4 passos manuais na lista do olho).
9. Doação real do Guilherme logo depois do "lançado" (Ko-fi, webhook, e-mail); alinhar o `CLAUDE.md` › Licença com a decisão 8 de 23/11.
10. Conferir o app de teste contra o rascunho da release antes de publicar.
11. As duas branches guardadas viram PR agora, depois do item 2.
12. Ajuste de docs (etapa própria): caixas da L.33 e da L.34, "nome provisório" no `docs/00`, `roadmap.md:161`, L.12 com a marca, `set-scale` no `decisoes.md`, caixa do que vai ao `simracing-tools-web`, `docs/10` com o registro do que passou, os textos desatualizados do eixo qualidade.

**C. Código**
13. Registrar a exceção da regra 1 (contas de posição e de janela em `Overlays/Hosting` e `Settings`, sem WPF, com teste) no `docs/01` e no `decisoes.md`; mover para o Core depois da 0.1.0.
14. `set-scale.ps1`: conferir o DPI do processo e recusar com o app aberto.
15. `PITWALL_API_URL` e `PITWALL_UPDATE_URL` no Release: só HTTPS ou loopback.
16. Antes da 0.1.0: download preso em "Baixando", código morto do `UpdateClient`, saída do `OverlayGuard.FailingChanged`, relógio injetável na busca de 5 s (e a frase no `docs/01`). O resto (C8 a C12) depois da 0.1.0.

**D. Processo**
17. Mudanças no `CLAUDE.md`, `papeis.md`, agentes e skills: só com a frase do Guilherme na conversa, citada no commit; o Orquestrador aplica numa branch, com o diff antes; o `CLAUDE.md` sai do `/ajuste`.
18. "Pode rodar" antecipado: vale só na mesma etapa e no mesmo roteiro, até a primeira falha ou o fim do dia; nunca para a corrida (`race-launch.ps1`).
19. O Orquestrador pode rodar os roteiros de `tools/qa` direto; o testador continua com o veredito por commit; as fotos o Orquestrador lê e diz que leu; o olho ao vivo é do Guilherme.
20. Trava instalada × versionada: o Guilherme rodou os dois comandos ("comando ok", 27/11); o auditor passa a poder ler `.git/pitwall-guard.sh` e `.git/config`.
21. Na 4ª rodada do revisor, o Orquestrador para e pergunta; decisão de produto no meio vira etapa nova (salvo se o critério de aceite depender dela); em item de interface a tela vem logo depois da 1ª aprovação; revisor e testador em paralelo da 2ª rodada em diante, com diff pequeno, e o revisor sem repetir build e testes (um BLOQUEIA/DEVE anula o veredito do testador naquele hash); o `/etapa` aceita a tela antes do PR; etapa só de docs = revisor + PR, sem testador, com o check só Debug; NITs juntos numa rodada final; a nota fechada num commit no fim.
22. Data sempre a local do PC; cada "decisão para você" diz se a premissa foi conferida (arquivo:linha) ou não; a nota do diário abre com "Estado final" em até 15 linhas.
23. Remover os 15 worktrees antigos de `%TEMP%`, um por um, com pergunta, sem apagar branch.
24. O hook e o `settings.json` passam a citar a pasta `PitWallHUD-release`; o Guilherme reinstala.

**E. Qualidade**
25. A meta de RAM vale a média (como a CPU), com a máxima junto; o `perf.ps1` dá PASSOU/FALHOU contra 10 % e 80 MB.
26. Comando fixo da L.35: `perf.ps1 -Profile all -InputsSplit -Drivers 32 -Seconds 600 -YamlEvery 5`; mais uma rodada com 60 carros (sem meta) e uma com `-Record`.
27. Ensaio antes da L.7: o Guilherme roda o `publish.ps1` assinado e o smoke no commit candidato; a atualização de ponta a ponta com instalador real numa etapa própria, de preferência no Windows Sandbox (desenho a aprovar).
28. S2 da corrida em Debug com a licença de teste e os sons ligados (a S2 não conta para a medição).
29. A nota da L.1 ganha: atalhos globais com o jogo em foco, sons, troca de perfil por carro com o carro real, posição após o pit, opacidade.
30. Stint laranja a 85 % fica para depois da 0.1.0; o limite de 30 voltas do pneu vai para o Core com teste, sem "configurável"; `docs/04` e `docs/05` iguais ao código.
31. Teto de alocação do redesenho do Standings e do Relative depois da 0.1.0; agora o `EnsureExactCounter` nos dois testes do conector e a frase do `docs/10`.
32. O `/release` exige o "Run workflow" completo na main, no hash da release.
33. Repetir a varredura do `test-loop.ps1` no commit candidato; esperas de 5 para 15 s nos testes do conector.
34. As gravações da corrida ficam em `pw-gravacoes`; a conferência sem janela com `.pwrec` fica para depois da 0.1.0.

## Ordem do trabalho combinada
1. Registro (esta nota, um `/ajuste` só de docs).
2. L.37: preparar a corrida e a medição (decisões 1, 14, 25, 26).
3. As duas branches guardadas (decisões 2, 11, 28, 29).
4. L.38: processo (4, 8, 17 a 22, 24, 32), aplicado pelo Orquestrador.
5. L.39: limpeza de código (13, 15, 16, 30, 31, 33).
6. L.40: tela do arrasto à esquerda (5) e a medição (26).
7. L.41: ensaio do publish e da atualização (27).
8. L.42: a lista "para o olho" e a L.4 (6, 7).
9. Corrida (L.1), notas finais e `/release` (9, 10, 34).

O ajuste de docs da decisão 12 vai numa etapa própria, ainda sem caixa; as decisões 23 (worktrees) e 27 (desenho do Windows Sandbox) pedem pergunta ou aprovação no momento.

## O que o registro não fez
Só documentação: nenhum código, nenhum arquivo de `.claude/`, nada de `CLAUDE.md` (as decisões 4, 9 e 17 mexem nele e entram na L.38, com a frase do Guilherme citada). O `docs/01` (exceção da regra 1, decisão 13) fica para a L.39.
