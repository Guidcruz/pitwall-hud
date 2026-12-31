# Auditoria geral de 2026-11-23

_Andamento (2026-11-23)_

## Do que se trata
Auditoria geral da 0.1.0 em 4 eixos (planejamento, código, qualidade e processo), cada um numa invocação separada do
auditor, sobre a main `1b20652`. Período coberto: de 03/11 a 21/11, com 58 merges (45 PRs, #2 a #46, e 13 ajustes).
A anterior foi a de 2026-11-02, registrada em [`2026-11-03-decisoes-da-auditoria.md`](2026-11-03-decisoes-da-auditoria.md).

## Números
- Build com 0 avisos; 1.842 testes verdes, duas vezes.
- Nenhum merge sem PR ou sem ok; uma nota do diário por merge.
- 62 achados: planejamento P1 a P16 (5 altos), código C1 a C14 (2 altos), qualidade Q1 a Q15 (3 altos), processo R1 a R17 (5 altos).

## Achados

### Planejamento (P)
- P1 alta: promessa ao apoiador (decisão 1).
- P2 alta: a ordem L.3/L.7 não fecha (decisão 8).
- P3 alta: perfil de versão mais nova sem caixa (decisão 2).
- P4 alta: a L.1 espalhada em mais de 10 notas e itens que a F1600 não confere (decisão 11).
- P5 alta: o `docs/12` com o anexo (decisão 13).
- P6 média: L.21 a L.24 `[x]` com tela pendente (decisão 9).
- P7 média: L.9 a L.12 (decisão 10).
- P8 média: Kit e Endurance (decisão 12).
- P9 média: Broadcast e iR/Lic sem caixa (decisão 12).
- P10 média: L.4 descrita com o estado de outubro (Termos em 404, e-mail, a frase "menos de 1% de CPU" no site).
- P11 média: a L.2 medida antes das L.10 a L.24 (decisão 6).
- P12 média: decisão das `.pwrec` para trás (decisão 15).
- P13 média: propostas para fechar (decisão 14) e achados das notas sem linha: "parado" sozinho na conta da parada (L.17); a legenda do céu cortada (L.17); o selo "só em corrida" (L.24); NITs 7 e 9 da L.21.
- P14 baixa: "onde se reflete" velho no `decisoes.md`.
- P15 baixa: "a decidir na implementação" ainda no `docs/03`.
- P16 baixa: números velhos (`docs/10`: esquema 3 em vez de 5; roadmap de 02/11; a caixa 10.4).

### Código (C)
- C1 alta: Ed25519 do instalador (decisão 3).
- C2 alta: perfil de versão mais nova (decisão 2).
- C3 média: alocação do `TrackMapTracker` e do `SectorTimesTracker` (decisão 5).
- C4 média: `PITWALL_UPDATE_URL` (decisão 4).
- C5 média: gravação sem nova tentativa (decisão 5).
- C6 média: a thread de telemetria não se recupera (decisão 5).
- C7 média: `docs/01` atrás do código.
- C8 média: `OverlayConfigViewModel` com 748 linhas, refatorar depois do lançamento.
- C9 baixa: contas do Combustível fora do Core.
- C10 baixa: 3 chaves sem uso e nenhum teste de chave literal em C#.
- C11 baixa: "PIT", "min" e "h" fixos.
- C12 baixa: `LoadAllProfiles` relê tudo.
- C13 baixa: duplicações ("pista|config" em 4 lugares).
- C14 baixa: comentário ".NET 8"; a URL de upload do feedback sem `IsSecure`; o `_numbers` do Mapa.

### Qualidade (Q)
- Q1 alta: a regra 6 não provada no jogo, e a medição de antes de 51 commits (decisão 6).
- Q2 alta: L.22 a L.24 nunca vistas na tela (decisão 9).
- Q3 alta: escala acima de 100 % nunca vista (decisão 7).
- Q4 média: `docs/10` atrás do app.
- Q5 média: itens do checklist sem teste nem roteiro.
- Q6 média: o `race-launch.ps1` aceita a pasta real (decisão 4).
- Q7 média: o README do `tools/qa` velho (`schemaVersion` 3).
- Q8 média: roteiros que não rodaram depois da L.21.
- Q9 média: o que as medidas sem janela não pegam.
- Q10 média: pontos do `docs/05` e `docs/06` sem conferência real (±iR, REB…).
- Q11 baixa: os testes cobrem o `docs/05`.
- Q12 baixa: pouca fragilidade, sem CI.
- Q13 baixa: roteiros sem `PITWALL_UPDATE_URL` (decisão 4).
- Q14 baixa: o `run-all.ps1` mata qualquer `PitWallHUD`.
- Q15 baixa: BOM e travas dos botões em ordem.

### Processo (R)
- R1 alta: o `testador.md` diz Debug, "sempre no carro" e dois monitores (decisão 18).
- R2 alta: o Windows esvaziou um worktree em `%TEMP%` (decisão 16).
- R3 alta: o `git -C` nos worktrees não está em nenhum papel (decisão 18).
- R4 alta: caixas `[x]` com tela pendente (decisão 9).
- R5 alta: código depois do portão nos #37 e #30, e "Testador substituído" (decisão 17).
- R6 média: `rm -rf /c/...` (decisão 19).
- R7 média: `gh api` de escrita (decisão 19).
- R8 média: o `/release` sem árvore limpa, sem hash automático, sem draft e sem conferência depois (decisão 18).
- R9 média: Ed25519 (decisão 3).
- R10 média: apagar a branch no merge desligado na API (decisão 20).
- R11 média: quem roda a tela (decisão 18).
- R12 média: o ajuste `a323a65` acima do limite (decisão 21).
- R13 média: o `pre-push` protege menos do que parece (decisão 21).
- R14 baixa: `pw-merge-achados` (decisão 22).
- R15 baixa: repetição no CLAUDE.md (decisão 18).
- R16 baixa: textos soltos ("44 antigas", `escritor.md` sobre o README, formato da data do ok).
- R17 baixa, informativo: os portões só têm registro em texto de agente.

## As 22 decisões
Todas confirmadas pelo Guilherme em 23/11, com "recomendados". Cada uma está também no `docs/decisoes.md`.

**A. Produto e código, antes de lançar**
1. A tabela de apoiador promete 6 recursos que o app mostra como "Em breve" (4 do Standings: projeção após o pit, tendência de ritmo, iR/Lic personalizada, Broadcast; 2 do Relative), e o selo diz "4 extras liberados". Marcar "Em breve" no `docs/00`, no `docs/07` e no site, e o selo conta só o que funciona. Item 7.
2. Perfil ou `settings.json` de versão mais nova é rebaixado e regravado sem aviso, e a migração grava por cima sem cópia. Na 0.1.0, recusar com aviso, sem gravar, e fazer backup antes da migração também no gratuito. Item 5.
3. O instalador só é conferido pelo SHA-256, que vem da mesma release, e o app instala em silêncio; o `auditor.md` cobra um Ed25519 que não existe. Assinar com Ed25519 no `publish.ps1`, com a chave do Guilherme, e conferir no app antes da 0.1.0, porque a conferência tem de estar na primeira versão. Item 6.
4. O app de teste consulta o repositório público e, depois do lançamento, poderia instalar por cima do app real. `PITWALL_UPDATE_URL` obrigatório no ambiente de teste (hook, CLAUDE.md, roteiros); o app não se atualiza fora da pasta padrão; o `race-launch.ps1` recusa a pasta real. Item 2.
5. Robustez: gravar com nova tentativa, sem caixa modal; a thread de telemetria se recupera de erro; `TrackMapTracker` (976 B por quadro) e `SectorTimesTracker` (144 B) deixam de alocar; o teste de alocação passa a cobrir o `OnSnapshot` inteiro. Item 5.
6. Medir o desempenho de novo: simulador com `-YamlEvery 5` no commit final, e no jogo, na L.1.
7. Antes de lançar, o Guilherme põe um monitor a 125 % e a 150 % e vê o redesenho e o modo edição.

**B. Lançamento e roadmap**
8. Ordem: L.4 → L.1 → L.7 → L.3 com apoiador manual → "lançado".
9. Caixa L.25 para a conferência na tela do redesenho, e o `/release` exige que nenhuma caixa tenha "Falta o teste na tela" (o `/release` muda no item 3).
10. O portão na tela das L.9 a L.12 está dado; o resto vai para a L.1.
11. L.1: nota única em três colunas e segunda sessão com a IA em GT3 com parada; chuva, amarela, equipe e sessão hospedada "a conferir" nas notas da versão.
12. Extras: fica só a Análise (Kit de transmissão e Endurance saem, item 7). Broadcast e iR/Lic do Relative ganham caixas em "Depois da 0.1.0".
13. O `docs/12` diz que o e-mail "Sua chave" leva o `.pwlic` anexo, contra a decisão de 09/10. Corrigir no item 7 e o Guilherme levar ao `simracing-tools-web`.
14. Propostas: fechar as das linhas 179 e 185; fazer a 182 no item 2; a 184 fica para depois.
15. As gravações `.pwrec` ficam fora do repositório, numa pasta combinada; o `docs/10` é atualizado no item 8.

**C. Processo**
16. Os worktrees passam para `C:\Users\guidc\pw-wt\`, fora de `%TEMP%` e do OneDrive (o Windows esvaziou um em 23/11). O Orquestrador remove com `git worktree remove`, com pergunta, depois do merge, sem apagar a branch.
17. Commit em `src/` ou `tests/` depois do veredito volta ao revisor e ao testador; acaba o "Testador substituído"; workflow de build e testes nos PRs (item 9).
18. Agentes e skills alinhados com o CLAUDE.md, as 4 travas do `/release` (árvore limpa, hash conferido sozinho, `--draft`, conferir depois de publicar) e o CLAUDE.md sem repetição. Item 3.
19. Hook furos 6: `rm -rf /c/...` e `gh api` de escrita no privado. Item 4.
20. O Guilherme confere "Automatically delete head branches" (a API diz desligado).
21. Mantidos: o limite de 3 arquivos do `/ajuste` (o `a323a65`, de 15/11, passou dele e fica como exceção registrada) e o `pre-push` como está, documentado.
22. Resto `.git/worktrees/pw-merge-achados`: limpo pelo Guilherme em 23/11.

## Ordem do trabalho combinada
1. Registro (esta nota).
2. Ambiente de teste seguro.
3. Processo alinhado.
4. Hook furos 6.
5. Robustez.
6. Assinatura do instalador.
7. Apoiador sem promessa vazia.
8. Docs e limpezas.
9. Build e testes nos PRs (CI).
10. L.25, escala e desempenho, e a L.1.

No lançamento: L.4 → L.1 → L.7 → L.3 (com apoiador manual no painel) → só então ligar o "lançado" no servidor.

## Limpeza do `pw-merge-achados`
O resto `.git/worktrees/pw-merge-achados` (que dava "Permission denied") foi limpo pelo Guilherme em 23/11, com `attrib` e `Remove-Item`. O aviso sumiu.

## Lista consolidada do que conferir antes da 0.1.0
Vem do eixo qualidade; é a base da nota única da L.1 (decisão 11), que virá depois.

**A. Na tela, sem o jogo (roteiros)**
1. `dry-check.ps1` em todos os roteiros.
2. `run-all.ps1` no commit final: robustness, startup-failure, edit-mode, inputs-split, exit, activation (com o caso `limit` "PC 1, PC 2, PC 3"), backup-profiles-updates, special-cases, app-screens e perf.
3. Fora dele: `game-screen.ps1 -GameMonitor 5120x1440 -Answer`; `edit-mode.ps1 -OnlyGrid` nos três pacotes; `overlay-shot.ps1` do Standings em treino e em corrida, e do Radar `CarsApproaching`; `map-shot.ps1` redonda e retangular.

**B. No olho**
4. L.21: menu de perfil (foco, Esc), Análise apagada, trilho de ícones, painéis da tela Overlays, opacidade.
5. L.22: atalho regravado, alt-tab e bandeja, menus da barra, faixa do "?", Radar com 2 sessões, "Restaurar esta seção", tema claro.
6. L.23: Configurações em 4 tamanhos e em espanhol, seção no topo, Tab e Espaço na miniatura, o "?" das 8 seções, "Trazer todos" com o backup, passo 4 a 900×620.
7. L.24: "alterada", lista de formatos, Caber/Tamanho real, Sessão em Treino, Radar nas 4 cenas, Mapa 2b e a rotação.
8. L.9 a L.12: portão dado (decisão 10).
9. Escala a 125 % e a 150 %.
10. Checklist sem roteiro: tema claro e 5 acentos, opacidade, apoiador bloqueado e liberado na prévia, teclado, atalho já em uso.
11. Passos manuais do README: ativação por arquivo, exportar e importar, "Alterar pasta", diagnóstico.
12. Achados pequenos: "parado", legenda do céu, 1080p a 150 %.

**C. No jogo (L.1)**
13. Desempenho por 10 minutos ou mais com 30 carros ou mais.
14. Janela sem bordas, sem roubar o clique, sem piscar; some na garagem e no replay.
15. "Na tela do jogo" com a janela real.
16. "Mostrar em" passando de treino para quali e para corrida.
17. Tabelas (L.10).
18. Combustível (L.11): "no menu", parada, reabastecimento.
19. Delta.
20. Setores.
21. Inputs: embreagem, volante, RPM, TC.
22. Mapa: encaixe, pit lane, pistas curta e longa.
23. Radar "Com carro chegando · 3 carros".
24. Desconexão.
25. Outra sessão: chuva, amarela, equipe, hospedada, `FlairName`, REB, ±iR contra o resultado oficial.

**D. No lançamento**
26. Auditoria de segurança.
27. `publish`, SHA-256 e smoke.
28. Instalador e desinstalador.
29. Ativação real (L.3).
30. Site (L.4).
31. O app instalado dizendo "em dia" contra o repositório público.
