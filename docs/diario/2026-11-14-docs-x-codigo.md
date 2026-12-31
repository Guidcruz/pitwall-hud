# Docs alinhados com o código (2026-11-14)

Branch `etapa/docs-x-codigo`, vinda dos achados 3, 4, 8 e 9 do eixo A da auditoria geral de 2026-11-02 e do grafo de
projetos do eixo B. Só documentação e site; nenhum arquivo de código, `.resx` ou `.claude/` mudou. Ligada na linha
"Depois da auditoria de 2026-11-02" do roadmap. O que vale é o código (regra 8 só entre `docs/` e mockup).

- **`docs/01` §Solução:** a árvore foi reescrita a partir das pastas reais de `src/`, `tests/` e `tools/`. Saiu
  `Core/History/` (não existe) e os nomes que nunca foram escritos (`PitWindow`, `PaceTrend`, `StintTracker`…); entraram
  `Tracking/`, `Telemetry/`, `Formatting/`, os `Calc/` reais, `Overlays/Sectors`, `Preview`, `Assets` e `Native` (a
  casa do P/Invoke de janela e monitor), os testes `PitWall.Overlays.Tests` e `PitWall.App.Tests` e as ferramentas
  `track-maps` e `migracao`. A tendência de ritmo (2.6) e o aprendizado de pit (2.7b) aparecem como futuro.
- **`docs/01` §Fluxo e §Persistência:** `DerivedState` não existe; quem acompanha cada carro é o `RaceTracker` (e os
  outros `*Tracker`, chamados pelo `TelemetryService`), e as contas são funções do `Calc/`. O `data\pit-history.json`
  está marcado como futuro (2.7b); hoje o modelo de pit usa os padrões fixos da 2.7a.
- **`docs/01` §Grafo de projetos (novo):** a tabela de .NET e referências que o `RepositoryRulesTests` trava, a regra
  de que uma referência nova é decisão do Guilherme (muda grafo, teste e `decisoes.md`) e a exceção dos catálogos do
  jogo. Decisão de 2026-11-12 registrada em `docs/decisoes.md`; as linhas "A fazer" dos catálogos, das gravações
  `.pwrec` e do worktree do testador foram fechadas.
- **9 overlays:** `docs/00`, `docs/01` (meta), `docs/03` (Completo e a sigla SEC), `docs/04`, `docs/10`, `docs/11`,
  `README.md` e as três páginas `site/*/pitwall-hud.md` (que ganharam a linha do Setores). As medições antigas com 8
  overlays, o diário e a caixa 3.8 ficaram como estão (são histórico).
- **Frase de FPS do site:** fica "medido com os 8 overlays", que é o que de fato foi medido. Trocar por 9 ou por "todos"
  seria afirmar uma medição que ainda não houve; a L.2 do roadmap mede com os 9 e, quando fechar, o site é atualizado.
- **Revisão (segundo commit):** a sigla do Setores é `SEC` (`OverlaysPageViewModel`), não `SET`; a tabela do `docs/09` foi conferida linha a linha contra os três `.resx` (chaves `Cfg.OwnOpacity`, `Cfg.UseGeneral`, `Activation.Intro`, `Act.SupportButton`, `Fuel.BoxNowLaps`, `Fuel.Cfg.MandatoryShort` e os textos de `Act.KeyNote` e do Radar em espanhol); a frase de FPS do site passou a "8 overlays" sem artigo; o `docs/01` diz que o Inputs desenha no `CompositionTarget.Rendering` e que `SdkSimulator` e `ReplayRecorder` referenciam o conector de propósito.
- **Contradições:** `docs/03` (cor grátis é Laranja), `docs/04` (Standings sem "Fonte" na Aparência; só `Density`),
  `docs/06` (leitor próprio, não o IRSDKSharper), `docs/09` (`Onb.DoneTitleName`, `Cfg.SupporterFeatures`,
  `Cfg.OpacityGeneral` + `Cfg.OpacityGeneralSuffix`; `Std.YouAfterPit` marcada como futuro, 5.4).
- **Mockups:** seção "Divergências conhecidas (vale `docs/`)" no `design/README.md`; os mockups não foram refeitos.
- **`docs/10` §Testes com gravações:** diz que, até a corrida de conferência gerar `.pwrec`, os cenários do
  `SdkSimulator` fazem o papel. O `docs/papeis.md` já dizia que não se abre sessão no worktree do testador.
- **Fora do escopo, listado:** os comentários "8 overlays" em `Profile.cs` (linhas 5 e 31), `App.xaml.cs` (457) e
  `OverlayRendering.cs` (10), e o comentário "Âmbar é grátis" em `AccentColor.cs` (3; o enum `Amber` fica, é nome de código); o texto em inglês no `Strings.es.resx`; a linha da meta de CPU e do orçamento da regra 6 (L.2). A linha da fonte única da skill `/ajuste` estava feita (`docs/papeis.md`, tabela dos caminhos) e foi fechada no `decisoes.md`.
