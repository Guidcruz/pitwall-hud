# Nível de TC no Inputs (2026-11-14)

Branch `etapa/inputs-nivel-tc`. Sem caixa no roadmap; ligada na linha "Depois da auditoria de 2026-11-02". Decisões
do Guilherme do mesmo dia na linha nova de `docs/decisoes.md`.

- **O que mudou:** o Inputs ganhou a pílula do TC ao lado da do ABS. Ela mostra o **nível** do controle de tração (a
  regulagem `dcTractionControl`), não a atuação, que o jogo não informa. TC ligado: "TC 3" aceso, em azul (`#4DA3FF`,
  a cor do mockup `Inputs.dc.html`). Carro sem TC ou com ele desligado: a mesma pílula apagada, na cor de inativo do
  ABS, com "×" no lugar do número. Aparece com o item "ABS/TC", nos três layouts, em Juntos e em Separados (na parte do
  volante: é a mesma coluna da mesma view).
- **Onde ficou a regra:** `src/PitWall.Core/Calc/TractionControl.cs` (regra 1). `Level(double?)` arredonda a
  regulagem para o inteiro mais próximo, com o meio para cima (`MidpointRounding.AwayFromZero`: 2,5 vira 3); negativo
  vira 0, acima de 99 fica 99, nulo, NaN ou infinito viram nulo. `IsOn(int?)` é nível ≥ 1; `LevelText(int?)` dá o
  número ou o `OffMark` ("×"). Testes em `TractionControlTests` com os exemplos do `docs/05` §5.21.
- **Conector (regra 2):** `SnapshotBuilder` acha `dcTractionControl` no `Bind`, como as outras variáveis. Ausente, o
  `Find` devolve um `SdkVar` vazio, o `GetDouble` dá nulo e o `PlayerState.TractionControlLevel` (`int?`, último
  parâmetro opcional, depois do `SteeringMaxRad`) fica nulo. Testes: 3,0 → 3, 2,5 → 3, 0 → 0 e memória sem a variável
  → nulo. O `FakeSdkMemory.StandardVars` ganhou a variável.
- **Alocação (regra 6):** nenhum objeto novo por quadro; o `PlayerState` cresce 8 bytes (o `int?`). O
  `SnapshotAllocationTests` foi de 5,383 KB (medido na `main` antes da mudança) para 5,391 KB por quadro com 32
  carros, dentro do teto de 8 KB. No Inputs, o texto do número passa pelo `CachedText<int?>` da L.8 e só é refeito
  quando o nível muda (teste `InputsTractionControlTests` confere a mesma instância com o mesmo nível).
- **Gravações `.pwrec`:** o `PlayerState` vai inteiro para o MessagePack, então o nível entra nas gravações novas. Nas
  antigas o campo não existe e abre nulo (pílula apagada); teste em `RecordingTests`.
- **Textos (regra 5):** `Inp.Tc` ("TC") nos três `.resx`; a descrição do item `Inp.Cfg.Item.abs.Desc` deixou de dizer
  "quando o jogo informar a atuação" e explica o nível e a pílula apagada. O "×" é um símbolo, fixo no Core.
- **Simulador e prévia:** o `SdkSimulator` publica `dcTractionControl` a cada minuto de sessão: 0–20 s nível 3, 20–40 s
  nível 4, 40–60 s desligado. A corrida de exemplo (`SampleRace.Race`, base de todas as prévias, inclusive as três do
  Inputs) tem TC 3.
- **Docs:** `docs/04` §4 (as pílulas e a regra), `docs/05` §5.21 (nova), `docs/06` (nota da Etapa 7 e a linha da
  tabela), `docs/decisoes.md`; comentário do `InputsItems.Abs` sem o "quando o jogo informar a atuação".
- **Fora do escopo:** estimar quando o TC age, o `dcTractionControl2` de alguns carros e mudanças no ABS.

## Falta
- **Fotos na tela** (sem "pode rodar" nesta branch): Inputs com o simulador nos três estados (TC 3, TC 4 e apagado),
  Juntos e Separados (parte do volante), e a prévia do modo edição com TC 3.
- **Conferir no jogo:** o valor de `dcTractionControl` num carro com TC (se o número bate com o do jogo, se começa em
  0 ou 1, se vem com casas decimais) e num carro sem TC (se a variável some mesmo ou vem 0).
