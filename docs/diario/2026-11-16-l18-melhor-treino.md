# L.18, padrões dos overlays 4: "Melhor" sozinha em treino e quali (2026-11-16)

Branch `etapa/l18-melhor-treino`, a partir da `main` em `15028de`. Aprovada pelo Guilherme em 2026-11-16, caminho
completo. Vem do PAD-STD-3 da revisão de produto de 2026-11-15: em treino, quali e warmup o Standings ordena pela
melhor volta e não a mostrava. A caixa L.18 fica aberta no roadmap até a tela. Decisões no `docs/decisoes.md` (quatro
linhas de 2026-11-16: a do Guilherme e três propostas da implementação, marcadas).

## O que mudou

- **Core (regra 1):** `TableSessionRules.BestLap(chosen, outsideRace)` = a coluna ligada, ou a opção ligada fora da
  corrida. É a primeira regra por sessão que **põe** uma coluna; as outras só tiram. Sessão desconhecida conta como
  corrida (nada muda antes de saber), e a regra não depende do rating (contra a IA o treino também ordena pela melhor).
- **Layout:** `StandingsLayout.ForSession` liga a Melhor na cópia da sessão, junto com as que desliga. A configuração
  salva não muda e a Melhor entra na posição dela na ordem das colunas. O layout continua refeito só quando a sessão, o
  "alguém tem rating" ou as configurações mudam (`TableSessionRulesCache`); a regra é uma conta de `bool`, sem alocar
  (regra 6; o `Cache_does_not_allocate_per_table_update` passou a chamar a regra no laço).
- **Configuração:** `StandingsSettings.BestOutsideRace`, ligada no padrão. Na aba Colunas, grupo Tempos e ritmo, logo
  abaixo da Melhor volta, como as colunas (caixa e "?"), fora da contagem "N de 5 ativas" e da ordem das colunas.
- **Textos (regra 5), nos 3 `.resx`:** `Std.Cfg.BestOutsideRace` ("Mostrar a melhor volta em treino e quali" / "Show
  best lap in practice and qualifying" / "Mostrar la mejor vuelta en práctica y clasificación"),
  `Std.Cfg.BestOutsideRace.Desc` (o "?") e uma frase a mais no "?" da Melhor volta ("Em treino, classificação e warmup
  aparece sozinha (opção logo abaixo).").
- **Perfil salvo:** sem migração e sem mudar a versão (continua a 4): o campo ausente abre ligado (proposta).
- **Ferramentas, para a tela:** `SdkSimulator --session practice|qualify|warmup` (só o `SessionType` e o
  `SessionName` do SessionInfo mudam; "qualify" é "Lone Qualify", como o jogo manda) e, no `tools/qa/overlay-shot.ps1`,
  `-Session` e `-FactoryTables` (Standings e Relative de fábrica, sem o bloco de todas as colunas). O roteiro não fala
  com a produção (sem "Enviar", "Ativar", "Perdeu" nem "claim"; porta 1).

## Depois da revisão

Aprovada, com dois NITs:
- A lista "Ordem das colunas" da aba Colunas não mostra a Melhor que entra sozinha em treino e quali: o
  `IsColumnVisible` do `StandingsConfigViewModel` olha só a coluna. Não corrigido agora; acrescentado à linha da L.19
  no roadmap, para ver junto com o redesenho das telas de configurar.
- O `-ProfileExtra` com `"standings"` no `overlay-shot.ps1` só vale com o `-FactoryTables`: sem ele, o perfil já traz
  o bloco `"standings"` e o JSON ficaria com a chave repetida. Dito no cabeçalho do roteiro e no README dos roteiros.

Conferida na tela em 2026-11-17, no `f5872c1`, com `overlay-shot.ps1 -Overlay standings -FactoryTables -Session
Practice|Race -Speed 10 -Wait 40`: no treino, título "TREINO", a Melhor com o roxo da classe e a tabela ordenada por
ela, sem Pit, Int e ±iR (foto de 714×330); na corrida, Pit, Int e o ±iR de volta, sem a Melhor (778×330).

## Larguras (critério do Guilherme: o treino não fica mais largo que a corrida)

A Melhor ocupa 5,9 em (5,4 + 0,5 de vão). Em treino saem Pit (3,5), Intervalo (4,3 com 1 casa; 5,3 com 3) e o selo do
±iR da pílula (10,65 → 7,57 em, 3,08); Posições ganhas e a coluna ±iR já vêm desligadas no padrão. Medido no
`ColumnWidthTests` (a 100 %, em px de 13 px por em):

| Padrões | Corrida | Treino (antes da L.18) | Treino (agora) |
|---|---|---|---|
| Fábrica, Mínimo e Essencial, com rating, 1 casa | 816 | 674 | 751 |
| Idem, 3 casas | 839 | 684 | 761 |
| Idem, sem rating, 1 casa | 671 | 569 | 646 |
| Idem, sem rating, 3 casas | 694 | 580 | 657 |
| Completo, com rating, 1 casa (a Melhor já vinha ligada) | 973 | 789 | 789 |
| Completo, sem rating, 1 casa | 828 | 684 | 684 |

- Uma volta de 9:59,999 cabe na coluna: 64,0 px numa coluna de 70,2 (fonte mono do app, nos três idiomas, a 100 % e a
  115 %).
- A barra de cima continua sem alargar a caixa em treino (`InfoBarDefaultsTests`): a maior é a em espanhol a 115 %,
  353 px para uma tabela de 864 (era 776 antes da L.18).
- Fora do que o teste cobre: numa configuração própria em que a pessoa já desligou Pit, Intervalo e o ±iR, nada sai em
  treino e a Melhor alarga a tabela em 5,9 em. A opção desligada resolve; não pus uma regra de "só se couber" (mais uma
  regra escondida).

## Testes novos ou mudados

- `TableSessionRulesTests`: `Best_lap_shows_by_itself_outside_the_race` (os 5 tipos de sessão × as 4 combinações de
  coluna e opção) e `Best_lap_does_not_depend_on_the_rating`; o teste de alocação chama a regra.
- `StandingsLayoutTests` (em `StandingsFormatTests.cs`): `Practice_shows_the_best_lap_by_itself`,
  `Best_lap_option_off_follows_only_the_column`, `Best_lap_follows_the_saved_order`; os dois testes de treino que
  existiam passam a ter a Melhor.
- `ColumnWidthTests`: `Practice_table_with_the_best_lap_is_not_wider_than_the_race_one` (fábrica e os 3 pacotes, com e
  sem rating, 1 e 3 casas) e `Best_lap_fits_its_column` (3 idiomas, 100 % e 115 %).
- `StandingsSettingsTests`: o perfil de 2026-11-14 abre com a opção ligada; a opção desligada sobrevive ao JSON.

## Para conferir na tela (fica para o testador, com o "pode rodar")

O `edit-mode.ps1` mostra a corrida de exemplo, então o treino vai pelo simulador, com o `overlay-shot.ps1` (Debug,
pasta temporária, porta 1, `-sim`):

1. `overlay-shot.ps1 -Overlay standings -FactoryTables -Session Practice -Speed 10 -Wait 40 -Tag treino`: título
   "TREINO"; colunas Cl, status, Nº, bandeira, Piloto, Carro, pílula Lic · iR (sem o ±iR), Pneu, Stint, Última,
   **Melhor**, Gap; sem Pit e sem Int. A Melhor com os tempos, a mais rápida de cada classe em roxo, e as linhas
   ordenadas por ela.
2. O mesmo com `-Session Race -Tag corrida`: Pit e Int de volta, sem a Melhor. A foto do treino não pode ser mais larga
   que a da corrida (a tabela, 751 e 816 px a 100 %, mais a borda).
3. Opcional: `-Session Qualify` e `-Session Warmup` iguais ao treino; e a opção desligada, com
   `-FactoryTables -ProfileExtra '"standings": { "bestOutsideRace": false }'` pelo Git Bash (no PowerShell 5.1, com `\"`; ver o
   README dos roteiros), sem a Melhor no treino.
4. Na janela (Configurações do Standings › Colunas › Tempos e ritmo): a opção logo abaixo da Melhor volta, marcada, com
   o "?" nos três idiomas; o resumo do grupo continua "N de 5".
