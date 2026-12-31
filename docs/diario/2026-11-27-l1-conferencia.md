# L.1, parte 1: a nota única da corrida de conferência (2026-11-27)

## Estado final
- **Parte 1 feita** (escrita em 27/11, revista em 28/11): a nota que o Guilherme leva para a corrida. A **parte 2**, a
  corrida, é em outro dia; a caixa da L.1 continua aberta. Sem jogo, sem tela: nenhum roteiro rodou, só foram lidos.
- **S1, a corrida:** Release, perfil "tudo ligado", sons desligados, 30 carros ou mais. É a única que conta para a regra
  6, e os primeiros 10 min são **sem gravação** (`race-launch.ps1`, `-RecordAfter 600`; decisão de 28/11).
- **S2, a IA em GT3 com treino, corrida e parada:** **Debug**, licença de apoiador de teste, perfil de fábrica. Não
  conta para a medição (decisão 28 da auditoria de 27/11). Leva os itens que dependem do padrão e dos extras de
  apoiador.
- **A pasta da S2** sai do `perf.ps1 -PrepareOnly <pasta> -Profile default -License <chave dev>` (ajuste `pasta-s2`,
  na `main`). O perfil de fábrica liga só o Standings e os sons nascem desligados: no começo da S2, o Guilherme usa
  **Ajuda › "Rever a introdução" › Essencial** e **liga os dois sons à mão** (decisão 9 de 28/11).
- Grid da S1 abaixo de 30: uma **sessão curta extra, de 10 a 15 min**, contra a IA com 30 carros ou mais, em Release e
  "tudo ligado", só para a medição (comandos na tabela 3 e no passo 8); acima de 80 MB ou de 10 %, corrige e mede de novo (decisão 7).
- Fica para as notas da versão como "a conferir": chuva, amarela, equipe, sessão hospedada e ±iR contra o resultado
  oficial. Dispensados: 7.
- Depois: copiar as gravações para `C:\Users\guidc\pw-gravacoes\` antes de apagar a pasta temporária (decisão 4).

Branch `etapa/l1-conferencia`, criada da `main` em `68ca1e7` e trazida à `main` em 28/11 (auditoria de 27/11 e L.37),
no worktree `C:\Users\guidc\pw-wt\l1-conferencia`. Aprovada pelo Guilherme em 27/11 e de novo em 28/11 ("pode
começar"). Pedida pelas decisões 6 e 11 da [auditoria de 23/11](2026-11-23-auditoria.md) (e a linha de 23/11 em
`docs/decisoes.md`) e corrigida pelas decisões 2, 3, 22, 28 e 29 da [auditoria de 27/11](2026-11-27-auditoria.md) (achados
P3 e Q4).

## Fontes lidas
- [Pendências do jogo](2026-11-02-pendencias-do-jogo.md) e as notas que ela cita (Etapas 3, 5, 6, 7 e os
  [pedidos de 24/10](2026-10-24-pedidos.md));
- a lista "Conferir no jogo antes de lançar" da [Etapa 10](2026-10-09-etapa-10-polimento-e-lancamento.md);
- as corridas de 14/11 e 15/11: [Delta e Combustível](2026-11-14-corrida-delta-combustivel.md),
  [Mapa até a borda e TC](2026-11-14-corrida-mapa-borda-tc.md) e [pequenos](2026-11-15-corrida-pequenos.md);
- a [memória depois da correção do SessionInfo](2026-11-14-memoria-sessioninfo.md);
- L.9 a L.12: [L.9](2026-11-14-l9-implementacao.md), [L.9 redondo](2026-11-14-l9-redondo-ajuste.md),
  [tabelas](2026-11-15-overlays-tabelas.md), [combustível e delta](2026-11-15-overlays-combustivel-delta.md),
  [visual](2026-11-15-overlays-visual.md), mais o [nível de TC](2026-11-14-inputs-nivel-tc.md);
- a "Lista consolidada do que conferir antes da 0.1.0", bloco C, da [auditoria de 23/11](2026-11-23-auditoria.md);
- a [L.34](2026-11-27-l34-escala.md), a [L.37](2026-11-27-l37-preparar-corrida.md) e `docs/10` (checklist manual);
- `docs/06` (as seções "Conferido no jogo" e "Implementação (Etapa 7)").

Itens repetidos entre as fontes viram uma linha só. "Dispensado" só onde uma fonte ou uma decisão diz isso.
Fora desta nota ficam os itens na tela sem o jogo (blocos A e B da lista da auditoria: L.21 a L.25, tema claro,
passos do README): são do testador e do olho do Guilherme, não da corrida.

## Como ler
Estado: **já visto em <data>**, **conferir** ou **dispensado: <porquê>**. "Onde ver" diz em qual das duas sessões o
item aparece: **S1** = a corrida, Release, "tudo ligado"; **S2** = a IA em GT3, Debug, perfil novo no padrão, com a
licença de teste.

## 1. Janela, jogo e regras automáticas

| Item | Onde ver na corrida | Estado | Fonte |
|---|---|---|---|
| Overlay por cima do jogo em janela sem bordas, sem roubar o clique | S1, desde a largada | já visto em 09/10 e 15/10 (a corrida de 14/11 também correu com os overlays); **conferir** de novo, a lista pede "sem piscar" | [Etapa 3](2026-10-08-etapa-3-janela-e-modo-edicao.md), `docs/roadmap.md` L.1, auditoria item 14 |
| Overlays somem na garagem e no replay e voltam no carro | S1, depois dos 10 min, e S2, ao sair e voltar do box e ao abrir o replay | conferir | Etapa 10 (3), auditoria item 14 |
| "Mostrar em" passando de treino para quali e para corrida (as três marcadas no perfil) | S1: treino → quali → corrida | conferir | auditoria item 16, `docs/10` (L.19) |
| Introdução / "Rever a introdução" (Ajuda): o pacote Essencial liga os cinco overlays no perfil de fábrica, que nasce só com o Standings; o caminho de um usuário novo | S2, no começo (decisão 9 de 28/11) | conferir | [pasta da S2](2026-11-28-pasta-s2.md), `docs/03` |
| Perfil de fábrica no treino: os overlays ligados aparecem no treino (Treino, Quali e Corrida marcadas, L.19); o Combustível já não é "Sempre no carro" sozinho | S2, treino, perfil novo, depois do Essencial | conferir | L.19, [combustível e delta](2026-11-15-overlays-combustivel-delta.md) (a regra mudou depois) |
| "Na tela do jogo": os overlays nascem na tela da janela real do jogo | S2, perfil novo com o jogo no ultrawide | conferir | auditoria item 15, L.20 |
| Desconexão do jogo: fechar o iRacing no meio e voltar ("Aguardando o jogo…", overlays somem e voltam, históricos guardados) | S1, depois da bandeirada; o `race-shots.ps1` espera 10 min com o jogo fechado | já visto com o simulador (08/10, 10.4); **conferir** com o jogo de verdade | Etapa 10 (6), auditoria item 24, `docs/11` |
| Amarela de verdade: média do Combustível sem as voltas sob amarela, pace car fora das listas | S1 ou S2, se a IA trouxer bandeira | já visto com o simulador (10.4: 2,84 L/v antes e depois); a corrida real é **a conferir** nas notas da versão | Etapa 10 (4), decisão 11 |
| Corrida de equipe: nomes, troca de piloto; espectando o próprio carro, Inputs e Radar somem | fora da F1600 e da IA | já visto com o simulador (10.4, `--team`); no jogo, **a conferir** nas notas da versão | Etapa 10 (5), decisão 11 |
| Sessão hospedada e de liga: o `SeriesID` | fora da corrida contra a IA | **a conferir** nas notas da versão | [Etapa 6](2026-10-09-etapa-6-combustivel.md), decisão 11 |
| Chuva: o pneu de chuva (`CarIdxTireCompound`) | fora da corrida contra a IA | **a conferir** nas notas da versão | [Etapa 5](2026-10-09-etapa-5-standings-e-relative.md), decisão 11 |
| `FlairName` (bandeira) e "REB" | S1, fim da corrida, comparando com o resultado do jogo | conferir | auditoria item 25 |
| ±iR contra o resultado oficial | — | a conferir nas notas da versão: contra a IA o ±iR não aparece (decisão de 27/11, item 6) | auditoria item 25 |
| Reabastecimento numa parada longa (a troca de piloto fica com a corrida de equipe, a conferir nas notas da versão) | S2, na parada | conferir | auditoria item 18, `docs/10` |
| Treino → corrida: a regra por sessão das tabelas | S2 (treino e corrida) e S1 | as regras novas da L.10 são **conferir**; o treino em Winton e a corrida em Oulton Park de 14/11 foram antes dela | [tabelas](2026-11-15-overlays-tabelas.md) |
| Atalhos globais com o jogo em foco: Ctrl+Shift+E, H, P, M e 1 a 9 (podem bater com comandos do jogo) | S1, depois dos 10 min, e S2, apertando cada um com o iRacing em primeiro plano | conferir | auditoria de 27/11, decisão 29 (achado Q4) |
| Troca de perfil por carro, com o carro real | S2, com a licença: no treino, com o GT3, Perfil › Novo perfil "GT3" › Editar perfil… › "+ Carro atual" (confere o nome real do carro); voltar ao "Padrão" à mão (o app não desfaz). A troca sozinha só acontece quando o carro muda: no fim da S2, fechar e abrir o app de novo (`race-launch.ps1` na mesma pasta, `-Config Debug -RecordAfter 0`) e ver o perfil "GT3" voltar e o log "Troca de perfil por carro: <carro> → GT3" | conferir | idem, `docs/10` |
| Opacidade geral e por overlay, sobre o jogo | S1, depois dos 10 min, e S2, mudando na janela e olhando o jogo atrás | conferir | idem, `docs/10` |

## 2. Overlays, um a um

| Item | Onde ver na corrida | Estado | Fonte |
|---|---|---|---|
| **Standings (L.10):** no treino, sem Pos/±iR/Int/Pit; na corrida, as colunas voltam sozinhas | S1 e S2, treino e corrida | conferir | [tabelas](2026-11-15-overlays-tabelas.md), auditoria item 17 |
| Standings: gap e intervalo com 1 casa (o padrão; o "tudo ligado" não o garante) | S2, perfil novo, corrida | conferir | idem |
| **Standings:** Stint e Pneu com "—" até o carro sair do box; "0v" ao sair do pit lane; "—" de novo cerca de 1 s depois de voltar à garagem | S2, treino, pelos carros da IA no box | conferir | idem |
| **Relative (L.10):** nomes brancos no treino; cores por volta só em corrida; altura fixa com linhas vazias; pílula de rating fechada sem ninguém com rating | S1 e S2, treino e corrida | conferir; contra a IA, sem a pílula nas duas tabelas | idem |
| Dados do Standings batem com o jogo (pilotos, números, iRating, licença, classe, ordem) | S1 | já visto em 08/10 (treino, Oulton Park, BMW M2, 60 inscritos) | `docs/06` (Conferido no jogo, 08/10) |
| **Gap para o líder** na corrida (`CarIdxF2Time` traz a melhor volta no treino; falta a corrida) | S1, corrida | conferir | `docs/06`, [pendências](2026-11-02-pendencias-do-jogo.md) |
| Quem está na garagem aparece com `NotInWorld` e `Lap = −1` e isso não é desconexão | S1, treino | já visto em 08/10 | `docs/06` |
| **Combustível (L.11):** "no menu: X L" com o valor do jogo, mudando ao mexer no menu de pit; vermelho com menos que o necessário ou com o combustível desmarcado | S2, antes e durante a parada | conferir | [combustível e delta](2026-11-15-overlays-combustivel-delta.md), auditoria item 18 |
| Combustível: durante e depois da parada (o jogo desmarca o combustível ao terminar; a caixa deve ficar em "sem parada") | S2, parada | conferir (as variáveis `PitSvFlags` e `PitSvFuel` já foram lidas na gravação em 15/11) | idem, `docs/06` |
| Combustível: a posição estimada depois do pit, com a tabela real | S2, na parada, olhando a posição prevista contra a real depois dela | conferir | auditoria de 27/11, decisão 29 |
| Combustível: a Estratégia e o Planejador de apoiador no jogo | S2 (Debug, com o `license.pwlic` de teste) | conferir: a Estratégia só aparece no layout Completo, depois de 2 voltas válidas e quando a corrida exige parar por combustível (a corrida da S2 precisa ser longa o bastante); o Planejador aparece antes da largada da corrida com "Ainda sem consumo salvo deste carro nesta pista" (primeira corrida da combinação) e, na bandeirada, o log "Consumo salvo: …" | auditoria de 27/11, decisão 28, `docs/10` |
| Combustível: o bipe de alerta e o som do Radar | S2 (sons ligados) | conferir | idem, decisão 29 |
| Combustível: a média com escapadas curtas (regra nova: mais de 1 s fora da pista) e a marca de reabastecimento no pit | S1 e S2 | conferir | [corrida Delta e Combustível](2026-11-14-corrida-delta-combustivel.md) |
| `FuelLevel` limpo (só sobe no reabastecimento); `FuelUsePerHour` instantâneo | S2 | já visto em 14/11 | `docs/06` |
| **Delta:** o rótulo e a volta prevista nas três referências ("Sua melhor no evento", "na sessão", "Última volta limpa") | S1, a partir da volta 3 e depois dos 10 min: ligar "Volta prevista" no Delta e trocar o "Comparar com" pelas três referências, uma de cada vez | conferir (as correções vieram da gravação de Oulton Park) | [corrida Delta e Combustível](2026-11-14-corrida-delta-combustivel.md), roadmap L.1 |
| Delta: o número nas primeiras voltas; "—" ao parar na pista ou depois de um reboque, voltando na linha; 2 casas legível | S1 | conferir | idem, [combustível e delta](2026-11-15-overlays-combustivel-delta.md) |
| O que cada variável de delta quer dizer (`LapDeltaToBestLap`, `…SessionBestLap`, `…SessionLastlLap`) | — | já visto em 14/11, Oulton Park | `docs/06` |
| **Setores:** os setores numa volta com saída de pista; "—" no setor passado sem tempo e vazio no que vem; o `SplitTimeInfo` | S1 | conferir | idem, [pedidos de 24/10](2026-10-24-pedidos.md) |
| Setores: o layout vertical (o padrão, `SectorsLayout.Vertical`) | S1, o "tudo ligado" não troca o layout | já visto em 14/11 (Oulton Park, a coluna Atual, `docs/04` §9); conferir de novo na S1 (decisão 5, trocada em 27/11) | [pendências](2026-11-02-pendencias-do-jogo.md) |
| **Inputs:** a embreagem | S1 e S2, num carro com embreagem | conferir | pendências, `docs/06` |
| Inputs: o atraso sem o painel de diagnóstico | S1, depois dos 10 min (o `race-launch.ps1` fecha o painel quando liga a gravação) | conferir | pendências |
| Inputs: a barra de RPM acima da marcha com as luzes de troca do carro, o pisca no limitador, junto com as luzes do painel | S1 e S2 (carros diferentes) | conferir; os valores dos YAMLs da Mercedes e do MX-5 já foram lidos em 15/11 | [visual](2026-11-15-overlays-visual.md), `docs/06` |
| Inputs: o valor de `dcTractionControl` (se bate com o do jogo, se começa em 0 ou 1, casas decimais) num carro com TC e num sem TC | S1 e S2: um carro com TC e outro sem, se houver | conferir | [nível de TC](2026-11-14-inputs-nivel-tc.md) |
| Inputs separado: gráfico, pedais e volante nas três janelas, sobre o jogo | S1, com `-InputsSplit` no `-PrepareOnly` | conferir | pendências (24/10) |
| Inputs: volante no formato automático pelo nome do carro; sentido do volante e batente (marca vermelha) | S1 e S2 (dois carros) | conferir; o sinal (positivo = esquerda) é suposição de `docs/06` | pendências, `docs/06` |
| **Mapa:** o trecho até a borda, o zoom pelo alcance, a forma redonda | S1 | já visto em 14/11 (Winton e Oulton Park), com os ajustes feitos depois; **conferir** o resultado | [Mapa até a borda](2026-11-14-corrida-mapa-borda-tc.md) |
| Mapa: a direção nas curvas fechadas e nos grampos (ainda cortados na borda) | S1, pista com grampo | conferir | [L.9](2026-11-14-l9-implementacao.md), [L.9 redondo](2026-11-14-l9-redondo-ajuste.md) |
| Mapa: o pit lane gravado, a linha de chegada e os setores dentro do trecho | S1 e S2 (a parada passa pelo pit lane) | conferir | idem |
| Mapa: a volta inteira numa pista curta, e pistas longas (200 pontos: o trecho pode parecer poligonal) | só se a pista for curta ou longa | conferir | [L.9](2026-11-14-l9-implementacao.md), auditoria item 22 |
| Mapa: a pista clara e mais grossa, o contorno escuro nos pontos, carros por perto e no pit lane (L.12) | S1 e S2 | conferir | [visual](2026-11-15-overlays-visual.md) |
| Mapa: o encaixe do traçado gravado no oficial em Navarra (o mapa girava ~90°) | só em Navarra | conferir só se a pista for essa (decisão de 27/11, item 3) | [pendências](2026-11-02-pendencias-do-jogo.md) |
| Mapa: a direção do `YawNorth` (se o mapa sair espelhado) | S1 | conferir; o Mapa foi visto em 14/11 sem queixa de espelho, mas nenhuma nota registra a conferência | `docs/06` (Etapa 7) |
| Mapa: o vento (`WindDir`, de onde vem ou para onde vai) | S1, no cartão ou no Mapa que o mostre | conferir | `docs/06` (Etapa 7) |
| Mapa: os arcos de proximidade em volta da seta | — | dispensado: os arcos saíram, a borda acesa os substitui (decisão de 14/11, L.9) | `docs/decisoes.md` (14/11) |
| **Radar:** "Com carro chegando · 3 carros" (o "Aparecer" padrão; a S1 tem o Radar em "Sempre") e a cena com o carro ao lado | S2, perfil novo, em disputa | conferir | auditoria item 23, auditoria de 27/11 (P3) |
| Radar: `CarLeftRight` (0 a 6) | S1 e S2 | conferir | `docs/06` (Etapa 7) |
| **Sessão:** o cartão 2×2 (pista, ar, vento, condição), sem o tipo no cabeçalho | S2: ligar o Sessão à mão na tela Overlays (fica fora do Essencial), que nasce no padrão; na S1 ele mostra todos os itens | conferir | [padrões 1](2026-11-15-padroes-overlays-1.md) |
| "Border" das opções gráficas do jogo | — | dispensado: a nota de 02/11 só cita o nome, sem dizer o que olhar (decisão de 27/11, item 4) | [pendências](2026-11-02-pendencias-do-jogo.md) |

## 3. Desempenho (regra 6 e L.35)

| Item | Onde ver na corrida | Estado | Fonte |
|---|---|---|---|
| CPU média abaixo de 10 % de um núcleo e RAM média (memória privada) abaixo de 80 MB, **sem gravação**, com 30 carros ou mais, nove overlays, os primeiros 10 minutos | S1, o `race-shots.ps1 -Data` dá a média do trecho sem gravação com PASSOU ou FALHOU; o log do `MemoryMonitor` a cada 30 s | conferir (a L.35 pede esta medição no jogo; a meta vale sem gravação, decisão de 28/11) | roadmap L.35, [L.37](2026-11-27-l37-preparar-corrida.md), auditoria item 13 |
| Grid da S1 abaixo de 30 carros | uma sessão curta extra (10 a 15 min, no carro desde o começo) contra a IA, 30 carros ou mais: pasta nova do `perf.ps1 -PrepareOnly <pasta extra> -InputsSplit`, `race-launch.ps1 -Data <pasta extra>` (Release, `-RecordAfter 600`) e `race-shots.ps1 -Out <pasta extra>\prints -Data <pasta extra>` juntos, como na S1; fechar o app da S1 antes | conferir; acima de 80 MB ou de 10 %, corrige e mede de novo, sem lançar fora da meta (decisão 3 de 27/11 e decisão 7 de 28/11) | auditoria de 27/11, decisão 3 |
| A memória depois da correção do SessionInfo reenviado a cada ~5 s (era 88/107/127 MB no jogo, em Oulton Park) | S1, o mesmo log, comparando com 67–77 MB do simulador | conferir | [memória do SessionInfo](2026-11-14-memoria-sessioninfo.md), roadmap L.8 |
| Sem o salto de alocação perto dos 5 minutos | S1, o log (alocação por minuto) | conferir | [L.8](2026-11-14-l8-memoria.md) |
| Medição no simulador com `-YamlEvery 5` no commit final | fora do jogo | dispensado desta nota: é a primeira metade da L.35, do testador (decisão 6); no simulador, 32 carros deram 7,96 % e 72 MB em 28/11 (L.37) | roadmap L.35 |
| Medição de 14/11 e 15/10 (88–128 MB) | — | dispensado: valeu de antes das correções e dos 51 commits depois dela (auditoria Q1, P11); a medição nova substitui | [auditoria](2026-11-23-auditoria.md) |

## 4. Escala e telas

| Item | Onde ver na corrida | Estado | Fonte |
|---|---|---|---|
| Modo edição a 125 % e 150 % | — | dispensado: substituído pela L.34 (decisão 7 da auditoria); passou em 27/11 no `e756092`, 606 de 606 a 125 % e a 150 %, e à mão pelo Guilherme | [L.34](2026-11-27-l34-escala.md), roadmap |
| Escala inicial nova (100 % no ultrawide, onde antes nascia a 115 %; 85 % × altura lógica ÷ 1080, teto de 100 %) | S2, perfil novo, olhando o tamanho dos overlays sobre o jogo no ultrawide | conferir no jogo (a regra foi vista na tela sem o jogo) | L.34, decisão do Guilherme de 27/11 |
| As pílulas "Tela · N%", 85, 100 e 115 %, e o "Padrão" e o "Restaurar este overlay" voltando à escala da tela | S1, depois dos 10 min, ou S2, modo edição, em cima do jogo | conferir | L.34 (rodada 6) |
| A regra da maior parte do overlay na divisa entre telas (a tela de um overlay é a que tem a maior parte dele) | S1, depois dos 10 min, arrastando um overlay para a borda entre duas telas | conferir | L.34 (1º teste a 150 %) |
| A faixa do modo edição em três linhas centradas, com o "Concluir" fora do caminho do Standings e do Relative | S1, modo edição sobre o jogo | já visto em 27/11 (fotos, sem o jogo); conferir sobre o jogo | L.34 (rodadas 10 e 11) |
| Modo edição sobre o jogo: mover, redimensionar, snap, salvar e reabrir na mesma posição | S1, depois dos 10 min | conferir sobre o jogo; a L.34 mudou as contas do arrasto e do encaixe, e a Etapa 3 só viu o overlay sobre o jogo | Etapa 3, `docs/10` |
| 2 monitores com escalas diferentes | — | dispensado: a L.34 passou a 125 % e a 150 % com a 1920×1080; o jogo roda no ultrawide a 100 % | L.34 |
| Posições e tamanhos padrão dos cinco overlays do Essencial no 5120×1440 do jogo (sem sobreposição, margem) | S2, logo depois do Essencial, sem tocar nada | conferir | L.20, L.34 |

## 5. Gravação e dados do jogo

| Item | Onde ver na corrida | Estado | Fonte |
|---|---|---|---|
| A gravação `.pwrec` ligada sozinha aos 10 min (`-RecordAfter 600`) e o YAML de cada sessão guardado ao lado | S1 aos 10 min; S2 desde o começo (`-RecordAfter 0`); em `pw-gravacoes` | já visto em 14/11 (as gravações de Winton e Oulton Park); **conferir** de novo: o YAML guardado agora é o que deu o último `SessionInfo`, e o "Gravar" tem de pegar com o painel minimizado | [memória do SessionInfo](2026-11-14-memoria-sessioninfo.md), [L.37](2026-11-27-l37-preparar-corrida.md) |
| Os valores de troca do carro (`DriverCarSLFirstRPM` e os outros) no YAML da gravação nova | S1 e S2 | já visto em 15/11 (Mercedes em Oulton Park e MX-5 em Winton); só para os carros novos | `docs/06` |
| `LapDistPct` −0,0000 no primeiro quadro depois da linha | — | já visto em 14/11 (Oulton Park e Winton); o Delta e o Setores já tratam | `docs/06` |
| Luzes de troca diferentes por marcha | S2 | conferir (nunca olhado: o app usa um conjunto por carro) | `docs/06` |
| `QualifyResultsInfo` | S1, na quali, se houver | conferir | `docs/06` |
| Ativação real com a licença de produção | — | dispensado desta corrida: fica para o lançamento, pela L.3, com a doação do Guilherme ou um apoiador manual | [pendências](2026-11-02-pendencias-do-jogo.md), roadmap (ordem de 23/11) |

## Roteiro do dia

Montagem pelo `CLAUDE.md` › "Tela, jogo e ambiente de teste" › corrida de conferência e pelo
`tools/qa/README.md` › "Corrida de conferência" (passos 1 a 5). Nada abaixo foi rodado nesta etapa; o que vale é o
`README` dos roteiros no dia. O Claude só abre o que o Guilherme liberar, com o "pode rodar", e o "pode rodar" da
corrida nunca é antecipado (decisão 18 de 27/11).

**Antes (as duas sessões)**
1. Conferir se o `iRacingSim64DX11` está aberto: o `race-launch.ps1` **não** usa `-sim` de propósito, então a
   corrida de conferência é a única que roda com o jogo aberto. Os outros roteiros abortam.
2. Estado do Smart App Control (`VerifiedAndReputablePolicyState`) antes de abrir o app.
3. **Antes de abrir o `race-launch.ps1`:** conferir em qual monitor está o jogo (o ultrawide, 5120×1440, em
   (-343,1440), a 100 %) e que ele está em **janela sem bordas**: em tela cheia exclusiva o print sai preto. O VS
   Code continua como está, a não ser que o Guilherme peça.
4. **O `race-launch.ps1` compila antes de abrir** (L.37) e diz na primeira linha o commit e a data do
   `PitWallHUD.dll`: rodá-lo **antes de entrar no carro**, porque o build leva uns segundos de CPU, e conferir que o
   commit é o da `main`. Se o build falhar ou houver um `.bad` na pasta, ele diz "RESULTADO: FALHOU" e não abre nada.

**S1, a corrida** (Release, a única que conta para a regra 6)
5. Pasta de dados temporária nova (nunca a real: o `race-launch.ps1` e o `perf.ps1 -PrepareOnly` recusam), com o perfil
   "tudo ligado":
   `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -PrepareOnly <pasta temporária> -InputsSplit`
   (sem `-InputsSplit`, o Inputs fica junto). Grava só `settings.json` e `profiles\Padrão.json`: nove overlays com
   todas as colunas e opções, "Mostrar em" com Treino, Quali e Corrida, o Radar em "Aparecer: Sempre", sons do
   Combustível e do Radar desligados, introdução feita, atualização automática desligada e a janela principal não
   minimizada. Não abre o app nem o simulador e pode rodar com o jogo aberto.
6. `race-launch.ps1 -Data <pasta temporária>` (Release, o padrão; `-RecordAfter 600`, o padrão): abre o app com
   `--debug` e `PITWALL_MEMLOG=30`, minimiza o painel e a janela e **não grava nos primeiros 10 min**, que são a
   medição; depois aperta "Gravar" sozinho, sem mouse, sem teclado e sem tirar o foco do jogo, e fecha o painel. Fica
   rodando até lá: abrir em segundo plano. Define `PITWALL_DATA_DIR`, `PITWALL_API_URL=http://127.0.0.1:1/` e
   `PITWALL_UPDATE_URL=http://127.0.0.1:1/releases`; só o `-sim` fica de fora.
7. `race-shots.ps1 -Out <pasta>\prints -Data <pasta temporária>`, aberto junto: espera o app abrir (até 5 min), tira um
   print a cada 20 s com CPU (de todos os núcleos e de um núcleo) e memória do app e do jogo em `uso.csv`, e no fim
   dá a média do trecho sem gravação com PASSOU ou FALHOU contra a regra 6 (CPU média abaixo de 10 % de um núcleo,
   memória privada média abaixo de 80 MB), e o trecho com gravação à parte, sem meta. Só lê a tela. Não para sozinho
   se o jogo fechar: espera 10 min e termina quando o app fecha. O trecho sem gravação tem o painel minimizado e é um
   pouco mais pesado que o app do usuário; um FALHOU por pouco na memória se compara com o `perf.ps1` sem `-Record`
   antes de concluir.
8. **O que olhar na saída:** do `race-launch.ps1`, a primeira linha "binário: commit …" (o da `main`), "sem gravação
   até…" e "gravação ligada às…"; do `race-shots.ps1`, no fim, a linha "sem gravação: … regra 6: CPU …, memória …", com o
   PASSOU ou o FALHOU. O log do dia, em `<pasta>\logs`, é acompanhado ao
   vivo (o `MemoryMonitor` escreve a memória e a alocação a cada 30 s, e os erros de overlay aparecem ali).
   Treino, quali e corrida na sequência se der, para o "Mostrar em" mudando de sessão; no meio, fechar o jogo e voltar,
   o modo edição sobre o jogo, o replay e a garagem. 30 carros ou mais; abaixo disso, ver a sessão extra na tabela 3: pasta
   nova do `perf.ps1 -PrepareOnly <pasta extra> -InputsSplit`, `race-launch.ps1 -Data <pasta extra>` (Release,
   `-RecordAfter 600`) e `race-shots.ps1 -Out <pasta extra>\prints -Data <pasta extra>` juntos, como na S1, com o app da S1
   fechado antes.
   **Nos primeiros 10 min (até o "sem gravação até HH:mm:ss" do `race-launch.ps1`), só correr:** no carro, na pista,
   com os 30 carros ou mais na sessão; nada de garagem, replay, atalho, modo edição nem mexer na janela do app. Os 10
   min contam da linha "PitWall HUD aberto": entrar no carro logo depois dela. Se ficar parado na garagem mais de 1
   min nesse trecho, a média não vale (refazer com `-RecordAfter 900` ou usar a sessão extra).

**Entre a S1 e a S2:** fechar o app da S1 (o `race-launch.ps1` recusa abrir com outro PitWall HUD aberto). O
`race-shots.ps1` da S1 termina sozinho ("o PitWall HUD fechou: fim") e imprime as linhas "sem gravação: … regra 6: CPU
…, memória …" e "com gravação: …": é ali o veredito da regra 6.

**S2, a IA em GT3 com treino, corrida e parada** (decisão 11 de 23/11; Debug, não conta para a medição)
9. **Debug:** `race-launch.ps1 -Data <pasta da S2> -Config Debug -RecordAfter 0`. O Debug aceita a chave de desenvolvimento, e é por
   isso que a S2 vê a Estratégia e o Planejador do Combustível (decisão 28 de 27/11).
10. **A pasta da S2** (ajuste `pasta-s2`, [nota](2026-11-28-pasta-s2.md)), nesta ordem, com o "pode rodar" de cada um:
    - `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -PrepareOnly <pasta da S2> -Profile default -License "$env:LOCALAPPDATA\PitWallHUD-dev\license-private.key"` (no Git Bash: `tools/qa/perf.ps1` e `-License "$LOCALAPPDATA/PitWallHUD-dev/license-private.key"`)
    - `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\race-launch.ps1 -Data <pasta da S2> -Config Debug -RecordAfter 0`
    - `powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\race-shots.ps1 -Out <pasta da S2>\prints -Data <pasta da S2>`, aberto junto, só para os prints.

    O `-PrepareOnly -Profile default` grava só o `settings.json`, com a introdução feita, e **nenhum perfil**: o app cria
    o padrão de fábrica ao abrir. O `-License` gera o `license.pwlic` de apoiador de teste pelo `LicenseTool`, só com o
    **caminho** da chave (nunca se lê, imprime nem copia a chave), e só vale em Debug.
11. **O começo da S2** (decisão 9 de 28/11): o perfil de fábrica liga **só o Standings**, e os sons ("Aviso sonoro" do
    Combustível e do Radar) ficam no perfil, **desligados**. Então, ao abrir: restaurar a janela do app pela barra de tarefas (o `race-launch.ps1` a minimiza) e ir em **Ajuda › "Rever a introdução" ›
    Essencial**, que liga os cinco overlays do pacote, e **ligar os dois sons à mão**. Isso confere também o caminho de
    um usuário novo. É o perfil que o usuário recebe, para as regras da L.10 e da L.11, a escala inicial, as posições
    padrão e o Radar "com carro chegando" (com o Radar ligado pelo pacote).
12. **Um treino antes da corrida** contra a IA (as regras de treino da L.10 no perfil padrão), depois a corrida com uma
    **parada de verdade**, mexendo no menu de pit para o "no menu: X L" do Combustível. Qualquer grid. A S2 usa um GT3,
    com TC e luzes de troca diferentes do carro da S1.
13. `race-shots.ps1 -Out <pasta da S2>\prints -Data <pasta da S2>` junto também na S2, só para os prints; as médias dela **não** contam para a regra 6.

**Depois**
14. Fechar o app e o `race-shots.ps1`. **Copiar as gravações `.pwrec` para `C:\Users\guidc\pw-gravacoes\` antes de
    apagar a pasta temporária** (decisão 4 de 27/11, auditoria): são o caminho dos dados do jogo para os agentes. Prints
    e a pasta temporária só se apagam se o Guilherme pedir.
15. O Claude lê o `uso.csv` e o log, olha os prints e preenche o estado de cada item em nota nova do diário (esta não
    se edita depois da corrida).

## Fica para as notas da versão como "a conferir"
Decisão 11 da auditoria de 23/11. Entram nas notas da versão (`installer/release-notes.md`), em linguagem de quem
corre, como coisas que o app foi pensado para fazer e que ainda não foram vistas numa sessão real:
- **chuva**: o pneu de chuva nas tabelas;
- **amarela**: a média de combustível sem as voltas sob amarela (vista só no simulador);
- **corrida de equipe**: nomes, troca de piloto, Inputs e Radar sumindo quando outro piloto dirige (visto só no
  simulador);
- **sessão hospedada e de liga**: o reconhecimento da série;
- **±iR contra o resultado oficial** (decisão 6 de 27/11). O Setores vertical saiu desta lista: ver a decisão 5.

## Decisões do Guilherme de 27/11 ("Recomendado")
1. **Perfil:** o "tudo ligado" na S1, para medir a regra 6; um perfil novo, com o padrão, na S2, para ver as regras da L.10 e da L.11 como o usuário as recebe.
2. **Carros:** só a S1 conta para a medida, com 30 carros ou mais; a S2 pode ter qualquer grid.
3. **Pista:** a que ele escolher no dia; Navarra, pista curta e pista longa ficam para a próxima se a pista não for uma delas.
4. **"Border" das opções gráficas:** dispensada, porque a nota de 02/11 só cita o nome.
5. **Setores vertical:** ~~fora da corrida, "a conferir" nas notas da versão~~ (premissa errada). **Trocada no mesmo dia (Guilherme, "Recomendado"):** o vertical é o padrão (`SectorsSettings.cs`) e já foi visto em 14/11 em Oulton Park; conferir na S1, fora das notas da versão.
6. **±iR contra o resultado oficial:** vai como "a conferir" nas notas da versão, porque contra a IA não aparece.

Decisões de 28/11 (Guilherme, "Recomendados", às duas dúvidas que a nota trazia):
7. **Grid da S1 abaixo de 30:** uma sessão curta extra, de 10 a 15 min, contra a IA com 30 carros ou mais, em Release e
   "tudo ligado", só para a medição; a S2 continua em Debug, com o perfil padrão e a licença. Corrige a contradição
   entre as decisões 3 e 28 da auditoria de 27/11.
8. **A pasta da S2:** sai do `perf.ps1 -PrepareOnly -Profile default` com `-License` (ajuste `pasta-s2`, hoje na
   `main`; o parâmetro se chama mesmo `-License`).
9. **O começo da S2** (Guilherme, 28/11, "ok, recomendado"): ele usa Ajuda › "Rever a introdução" › Essencial, que liga
   os cinco overlays do pacote, e liga os dois sons à mão, porque o perfil de fábrica liga só o Standings e os sons
   ficam no perfil, desligados.
10. **A gravação na S2** (Guilherme, 28/11, "Recomendado"): a S2 grava desde o começo, com `race-launch.ps1 ... -RecordAfter 0`, porque ela não conta para a medição; só a S1 espera os 10 min sem gravar.

A dúvida do monitor do jogo não é decisão: virou o passo 3 do "Roteiro do dia". A revisão de 28/11 aplicou a auditoria de
27/11: decisão 2 (itens do perfil padrão para a S2, S2 com treino, linha do "Sempre no carro" corrigida, remissões a
"Dúvidas" tiradas), 3 (grid abaixo de 30), 22 (datas e "Estado final"), 28 (S2 em Debug com licença e sons) e 29 (atalhos,
sons, troca por carro, posição depois do pit e opacidade), mais a L.37 no roteiro. A nota não se edita depois da corrida;
o resultado vai numa nota nova do diário.

## O que mudou nos documentos
- `docs/roadmap.md`: a L.1 ganhou "Parte 1 (a nota única) feita em 27/11, revista em 28/11 ([nota](2026-11-27-l1-conferencia.md));
  falta a corrida". A caixa continua `[ ]`. A L.12 ganhou, na escala inicial, a observação "regra trocada na L.34,
  decisão de 27/11", sem apagar o histórico.
- `docs/decisoes.md`: três linhas da L.1, a de 27/11 (decisões 1 a 6) e as duas de 28/11 (7 e 8; 9).
- Sem código, sem `.resx`, sem `docs/13`: nada a levar ao `simracing-tools-web`.
