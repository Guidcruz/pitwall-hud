# Melhorias dos overlays A: tabelas (2026-11-15)

Branch `etapa/overlays-tabelas`. Caixa L.10 do roadmap. Etapa A das melhorias que saíram da revisão de produto e
design feita depois das corridas de conferência de 2026-11-14 (treino em Winton, corrida contra a IA em Oulton Park).
Decisões em sete linhas novas do `docs/decisoes.md`.

## O que mudou
- **R2, Relative com cores por volta só em corrida.** `RelativeEntry.LapColor(TableSessionRules)` devolve normal,
  voltas à frente ou voltas atrás; em treino, classificação e warmup, sempre normal. O `LapsAhead`/`LapsBehind`
  continuam iguais (o aviso de classe mais rápida usa o `LapsBehind`, que vale em qualquer sessão). A descrição da
  opção "Cores por volta" diz que só vale em corrida, nos três idiomas.
- **R1, Relative com altura fixa.** `RelativeCalculator.EmptySlots(entries, àFrente, atrás)` dá quantas linhas vazias
  vão acima e abaixo; o ViewModel as põe com chaves negativas no `CollectionSync` (−1… acima, −1001… abaixo), sem
  layout (nenhuma célula é criada), só com a altura de uma linha comum (2,2 em). Sem você na lista, nenhuma.
- **S1 e R3, colunas conforme a sessão.** `TableSessionRules` (Core) diz o que vale: `RaceSession` (corrida ou
  desconhecida) e `HasRating` (alguém com iRating ou licença; sem pilotos, sim). `StandingsLayout.ForSession` desliga,
  numa cópia, Posições ganhas, Pit, Intervalo e ±iR fora de corrida, e Lic/iR/±iR sem rating; a cópia vai para o
  layout, e a pílula é montada a partir dela (por isso perde o selo do ±iR em treino). O `RelativeLayout.Build`
  passa a configuração de rating pelo mesmo filtro: sem rating a coluna some; em treino a pílula fecha (7,57 em em vez
  de 10,65). A configuração salva não muda. As descrições das colunas que somem dizem isso, nos três idiomas.
- **Licença de preenchimento (conector).** O YAML de Oulton traz a IA com `IRating: 0` e `LicString: R 0.00`, e você
  com 1 e "R 0.01". Só o iRating virava nulo; a licença "R 0.00" deixava a sessão "com rating". Agora
  `SessionInfoParser.DriverLicense` deixa nula a licença R com SR ≤ 0,01 quando o iRating é 0, 1 ou ausente. Teste
  com os três YAMLs de Oulton: 33 pilotos, todos sem iR e sem licença, e `HasRating` falso.
- **S3, Standings com 1 casa.** `StandingsSettings.GapDecimals` (padrão 1), opção "1 casa (+12,5) / 3 casas
  (+12,460)" na coluna Gap da tela (vale também para o Intervalo), chaves `Std.Cfg.Gap1`/`Gap3` nos três `.resx`.
  `RaceFormat.TableGapDecimals` transforma qualquer valor que não seja 3 em 1. As amostras da tela passaram para
  "+12.5" e "+1.3". O `RaceFormat.Gap` guarda os formatos de 1 a 3 casas em vez de montar a string de formato a cada
  chamada.
- **S2, Stint e Pneu de quem não saiu do box.** `RaceTracker.IsOutOfPits(car)`: na pista ou fora dela sem estar no
  pit lane, ou com volta completada, última volta ou melhor volta. O `RaceTracker` guarda o "sim" por carro até a
  sessão mudar e publica `CarTracking.HasLeftPits` (último parâmetro, padrão `true`, para as prévias e os testes que
  montam a foto à mão). No Standings, antes disso: Stint "—", Pneu sem o ícone e sem o nome do composto, com "—" na
  idade (no formato "só ícone", aparece só o "—").

## Regra do "já saiu da garagem"
Escolhi só o que o snapshot tem (`TrackSurface`, `OnPitRoad`, `LapCompleted`, tempos de volta). O pit lane não conta
como saída (o `ApproachingPits` também não), porque o stint começa na saída do pit lane, como já era. Volta
completada ou tempo de volta cobrem o app aberto no meio da sessão, com o carro parado no box depois de rodar.

**Volta para a garagem (decisão de 2026-11-15, na rodada de ajustes depois do revisor e do testador).** Na primeira
rodada deixei como pergunta se o carro que volta para a garagem deveria voltar a "—"; o Guilherme respondeu "Sim, volta
a '—'", em qualquer sessão, com o stint recomeçando do zero na saída seguinte. Na implementação:
- **Garagem** = `TrackSurface.NotInWorld` e fora do pit lane (`RaceTracker.IsInGarage`). O box (`InPitStall`) e o pit
  lane não são garagem: na corrida, o stint segue a regra de antes (zerado no pit lane, recomeça na saída).
- Quem já saiu só volta a "—" depois de 1 s na garagem (`RaceTrackerOptions.GarageDelaySec`): um quadro solto fora do
  mundo não zera o stint (teste com 0,5 s na pista).
- Na saída seguinte, só a pista conta (as voltas de antes não valem como saída, senão o carro no box com 3 voltas já
  contaria) e o stint recomeça do zero, também quando o carro aparece direto na pista, sem passar pelo pit lane.
- Fora de corrida, o pneu também recomeça (do treino se sai da garagem com o jogo do setup). Na corrida, fora do mundo
  pode ser um reboque, então o pneu segue a regra das paradas (parada curta mantém); o carro rebocado mostra "—" no
  stint e no pneu do reboque até sair do pit lane, onde antes mostrava "0v".
- O carro visto pela primeira vez na garagem com voltas também fica "—".
- Exemplos com números no `docs/05` §5.9 e nos testes do `RaceTrackerTests` (garagem às 900 s, "—" a partir de 901 s,
  saída às 1020 s com stint 0v e pneu 0v, 1v e 1:20 às 1100 s). O 1 s, o pneu fora de corrida e o caso do reboque são
  propostas da implementação.

## Alocação (regra 6)
- O layout só é refeito quando a sessão, o "alguém tem rating" ou as configurações mudam: `TableSessionRulesCache`
  refaz as regras só quando a instância do `SessionInfo` muda, e o ViewModel compara as regras (um `record struct`,
  sem alocar) com as do layout atual. Teste: 10 mil atualizações com troca de sessão de vez em quando, 0 bytes.
- `EmptySlots` e `LapColor`: 0 bytes em 10 mil chamadas (teste). As linhas vazias são criadas uma vez e guardadas.
- `RaceTracker.Update`: o teste novo de 0 bytes entre publicações pegou 32 bytes por quadro que já existiam, o
  enumerador do `foreach` sobre `IReadOnlyList` (19.168 bytes em 599 quadros). Virou um laço com índice; agora 0.
- `SnapshotAllocationTests`: 5,391 KB por quadro com 32 carros, igual ao de 2026-11-14 depois do TC (teto 8 KB). A
  mudança no conector só roda quando o SessionInfo muda.
- Os ViewModels dos overlays não rodam num teste xUnit (pedem os recursos do `Application`); a parte nova que roda a
  cada atualização da tabela está nos testes do Core acima. A medição na tela fica com o `perf.ps1`.

## Testes
- Core: `TableSessionRulesTests` (novo), `RelativeCalculatorTests` (cores só em corrida, a sequência de Oulton 4+1,
  4+2, 3+4, 1+4 e as linhas vazias, alocação), `RaceTrackerTests` ("já saiu", nova sessão, alocação),
  `RaceFormatTests` (+13,312 → "+13,3"; +0,993 → "+1,0").
- Overlays: `StandingsLayoutTests` (treino, rating separado, sem rating, volta na corrida, padrão de 1 casa),
  `RelativeLayoutTests` (coluna da pílula fechada, pílula sem ±iR com 7,57 em).
- Settings: `StandingsSettingsTests` (perfil de 2026-11-14 sem `gapDecimals` abre com 1 e mantém o resto; 3 casas
  sobrevivem a salvar e abrir).
- Conector: `SessionInfoParserTests` (licença de preenchimento e as três sessões de Oulton sem rating).

## Docs
`docs/04` §1 (tabela das colunas e Regras) e §2, `docs/05` §5.3, §5.4, §5.9 e §5.17, `docs/06` (iRating e licença
de preenchimento), `docs/11` (tabela dos tipos de sessão e a seção nova "Sessão sem rating"), `docs/decisoes.md`,
`docs/roadmap.md` (L.10).

## Rodada de ajustes (depois do revisor e do testador)
- A volta para a garagem, acima, com as descrições do Stint e do Pneu nos três `.resx` ("e de novo quando ele volta
  para a garagem") e testes novos no `RaceTrackerTests` (garagem e saída de novo, garagem direto para a pista,
  0,5 s fora do mundo, box da corrida, garagem na corrida com o pneu mantido). O teste de alocação do `RaceTracker`
  continua em 0 bytes.
- O exemplo do Standings na tela de boas-vindas (`OnboardingViewModel`) formata o gap pelo `RaceFormat.Gap` com as
  casas do Standings, em vez de 3 casas fixas.
- As amostras do Gap e do Intervalo em pt-BR e es com vírgula ("+12,5", "+1,3"); o inglês fica com ponto.
- A L.10 do roadmap fica aberta até o portão na tela e a conferência no jogo.
- O teste de alocação do Relative aquece antes de medir.

## Falta
- **Fotos na tela** (sem "pode rodar" nesta branch), com o `SdkSimulator`, que só gera corrida e não põe carro na
  garagem:
  - Relative com 4 à frente e 4 atrás e "Mostrar carros no pit" desligado (o simulador tem no mínimo 12 carros, e
    com eles a lista quase sempre enche): quando carros entram no box, a caixa continua com 9 linhas e a sua linha na
    5ª. O caso de Oulton (poucos carros de um lado) se confere melhor no jogo.
  - Standings com o gap e o intervalo com 1 casa; a tela do Standings › Colunas › Gap com as duas opções e a prévia
    trocando de "+12,5" para "+12,460".
  - Treino, quali, sessão contra a IA e carros na garagem não aparecem no simulador: ficam para o jogo (ou para uma
    gravação `.pwrec` do treino, se houver).
- **Conferir no jogo (corrida de F1600):** no treino, nomes brancos no Relative, Standings sem Pos/±iR/Int/Pit e
  carros da garagem com "—" no stint e pneu, mudando para "0v" ao sair do pit lane e voltando a "—" cerca de 1 s
  depois de voltar para a garagem; na corrida, as colunas voltando
  sozinhas, as cores por volta de volta e o gap com 1 casa; se for contra a IA, sem a pílula nas duas tabelas.
- **Fora desta etapa:** S4 (Pneu × Stint), S5 (coluna "Melhor"), S6 (rótulos da barra), R4 (largura pelo
  cabeçalho), R5 (gap em destaque), R6 (sinal do gap nas pontas). As larguras do Gap (5 em) e do Intervalo (4,8 em)
  ficaram as de 3 casas: com 1 casa sobra espaço, e estreitar entra junto com o R4, se o Guilherme quiser.
