# L.36 Tema claro (2026-11-23)

_Andamento (2026-11-23)_

Branch `etapa/tema-claro`, a partir da `main` em `c2a5a80`, no worktree `C:\Users\guidc\pw-wt\tema-claro`. Aprovado pelo
Guilherme em 23/11 ("pode começar o tema claro em paralelo"). Caminho completo. É a proposta da L.25
([nota](2026-11-23-l25-correcoes.md), "Fora do escopo"), que entra no lançamento como L.36. Nada rodou na tela nesta branch
(sem "pode rodar"): só build, testes e a medida sem janela.

**Objetivo:** no tema claro, nenhuma cor fixa escura nem contraste ruim na interface do app; toda cor vem dos tokens do tema
(`design/tokens.json` → `tools/gen-theme.py` → `Themes/Dark.xaml`/`Light.xaml`), por `DynamicResource`. No escuro, as cores
ficam idênticas. Os overlays em jogo (`src/PitWall.Overlays`) ficam de fora: têm desenho próprio, sobre o jogo.

## O que mudou

- **O acento da interface por tema.** As chaves `Acc*` (`Accents/`) são as mesmas nos dois temas, e os overlays também as usam
  (`AccHi` no `Tone`, `Acc` e `AccOn` no modo edição): trocar o valor delas no claro mudaria os overlays. Por isso a interface do
  app passou a usar chaves próprias, `AppAccText`, `AppAccHi`, `AppAccBg`, `AppAccBd` e `AppAccBd2`, num terceiro dicionário
  por tema e acento (`Theme/AppAccents/{Dark,Light}/{acento}.xaml`), que o `ThemeManager` troca junto com o tema e com o acento.
  O `gen-theme.py` gera o escuro dos valores de hoje (`acc`, `accHi`, `accBg`, `accBd`, `accBd2`) e o claro do `appLight` de
  cada acento em `tokens.json`. O `AppAccText` é o acento como texto (no escuro, o próprio `acc`).
- **Seis tokens novos por tema** (`errorBg`, `errorText`, `dangerBd`, `controlBd`, `textOff`, `fastestLapText`), e os da
  pílula da L.25 (`chipBg`, `chipSuccessBg`, `chipSuccessBd`, `successText`) servindo ao resto do app. Valores e contrastes no
  `docs/02` (§Cor de destaque e §Tokens e medidas do redesenho, "Na rodada tema claro").
- **A introdução:** a prévia do Standings e do Relative é o desenho do overlay, escura nos dois temas, de propósito; fica. Mas a
  sua linha nela era o laranja fixo (`#33FF6A2B`, `#8CFF6A2B`, `#FF8A57`) e agora segue a cor de destaque, como no overlay
  (`docs/02`: "segue a cor de destaque"), com as chaves dos overlays (`AccColor` a 20 % e 55 %, `AccHi`); no laranja, igual. Os
  passos do topo e a tela do jogo tinham `#9AA1AD` e `#6C7380` fixos: viraram `TextMuted` e `TextFaint`.
- **Um erro de verdade no claro:** o fundo das mensagens de erro (`#2A1414`) ficava com o texto do tema claro por cima, a 1,0:1
  (o texto sumia). Agora é o `errorBg`, a 15,4:1.

## A varredura (`main` em `c2a5a80`)

Toda cor fixa em XAML e em C# de `src/PitWall.App` e `src/PitWall.UI` (fora os XAML gerados do tema): hexadecimal, cor com nome,
`Color.From*`, `Brushes.X`, as cores fixas de `Colors.xaml` (`status` e `race`) e as chaves do acento dos overlays. As linhas são
as da `main`.

**Hexadecimal nos XAML**

| Arquivo:linha | O que é | Decisão |
|---|---|---|
| `OnboardingWindow.xaml:61` `#9AA1AD` | a posição na prévia do overlay | exceção (a prévia é o overlay) |
| `OnboardingWindow.xaml:62,337` `#FF5C8A`; `:64,338` `#2B0712` | a cor de classe de exemplo (GT3) e o texto dela na prévia | exceção |
| `OnboardingWindow.xaml:67,68,341,349` `#E8EAEE` | o texto da prévia (diferença, nome, títulos) | exceção |
| `OnboardingWindow.xaml:334,346` `#0D0F13` | o fundo da prévia do Standings e do Relative | exceção |
| `OnboardingWindow.xaml:74,75` `#33FF6A2B`, `#8CFF6A2B`; `:77` `#FF8A57` | a sua linha na prévia, no laranja fixo | `PreviewMeBg`/`PreviewMeBd` (`AccColor` a 20 % e 55 %) e `AccHi` |
| `OnboardingWindow.xaml:194` `#9AA1AD` | o número do passo, no topo | `TextMuted` |
| `OnboardingWindow.xaml:197` `#6C7380` | o rótulo do passo | `TextFaint` |
| `OnboardingWindow.xaml:384` `#9AA1AD` | a marca do jogo não achado | `TextMuted` |
| `OnboardingWindow.xaml:395` `#9AA1AD` | o "+" de "mais jogos" | `TextMuted` |
| `AboutPage.xaml:165` `#12151B` | a inicial do mural | exceção: fica sobre as cores fixas do avatar, iguais nos dois temas, de 6,2:1 a 10,9:1 (teste) |
| `ActivationPage.xaml:60` `#2A1414` | o fundo da mensagem de erro | `ErrorBg` |
| `ActivationPage.xaml:90` `#3A1414` | o fundo do "Desativar" | `DangerBg` (o da L.21) |
| `ActivationPage.xaml:144` `#5A6170` | o que falta no gratuito, na tabela | `TextOff` |
| `BackupPage.xaml:52` `#2A1414` | o fundo da mensagem de erro | `ErrorBg` |
| `BackupPage.xaml:225` `#9AA1AD` | o tipo do backup na lista | `TextMuted` |
| `HelpPage.xaml:109` `#2A1414` | o fundo da mensagem de erro | `ErrorBg` |
| `Styles.xaml:396` `#C9CED6` | o texto do selo "Em breve" (`Badge.Soon`) | `Text2` |
| `Styles.xaml:574,919` `#5A6170` | a caixa e o anel desmarcados | `ControlBd` |
| `Styles.xaml:676` `#7A2E2E`; `:677` `#FF9A9A` | a borda e o texto do `Button.Danger` | `DangerBd`; `DangerText` (o da L.21) |

**Cor com nome:** `Styles.xaml:499,545,1078` `Fill="White"`, o botão das chaves: exceção (`docs/02`, componente 3, "botão
branco").

**Cores fixas de `Colors.xaml` (iguais nos dois temas) na interface**

| Arquivo:linha | O que é | Decisão |
|---|---|---|
| `Styles.xaml:395` `NeutralChipBg` (Static) | o fundo do "Em breve" | `ChipBg` |
| `Styles.xaml:399,400` `SuccessBg`, `Success` (Static) | o selo "Ativo" | `ChipSuccessBg`, `SuccessText` |
| `StandingsOptions.xaml:175` `NeutralChipBg` (Static) | o chip "Classe" da Ordem das colunas | `ChipBg` |
| `StandingsOptions.xaml:143` `Success` (Static) | o "Grátis" da coluna iR/Lic | `SuccessText` |
| `OverlayConfigPage.xaml:83` `Success` (Static) | o ✓ da sequência do Radar | `SuccessText` |
| `OverlaysPage.xaml:289` `Danger` (Static) | "atalho em uso" | `ErrorText` |
| `MainWindow.xaml:285`, `ActivationPage.xaml:202`, `HelpPage.xaml:255`, `TelemetryDebugWindow.xaml:98` `Danger` | textos de erro | `ErrorText` |
| `ScreenSection.xaml:121,122` `SuccessBg`, `SuccessBd` | a faixa "Agora" | `ChipSuccessBg`, `ChipSuccessBd` |
| `ScreenSection.xaml:81,134,136,167,168,226`, `ScreenPicker.xaml:46`, `HelpPage.xaml:252` `Success` | bolinhas, "Agora", "o jogo está aqui", a mensagem do formulário | `SuccessText` |
| `ActivationPage.xaml:57`, `BackupPage.xaml:49`, `HelpPage.xaml:106` `SuccessBg` | o fundo da mensagem de sucesso | `ChipSuccessBg` |
| `OnboardingWindow.xaml:201,202,263–288,366,370` `SuccessBg`, `Success` | os passos feitos, as marcas da boas-vindas e do jogo achado | `ChipSuccessBg`, `SuccessText` |
| `TelemetryDebugWindow.xaml:211` `RaceFastestLap` (Static) | a melhor volta no painel de diagnóstico | `FastestLapText` |
| `SettingsPage.xaml:137–169` `AccentSwatch*` | as amostras de cada acento | ficam (mostram o próprio acento) |

**O acento dos overlays na interface:** `AccBg` (22), `AccBd` (11), `AccBd2` (8) e `AccHi` (19) nos XAML, e o `Acc` como
cor de texto (26: as siglas dos cartões, o selo de apoiador, as mensagens, os links, o "HUD" do logo…) viraram `AppAccBg`,
`AppAccBd`, `AppAccBd2`, `AppAccHi` e `AppAccText`. Ficam com a chave dos overlays, de propósito: a marca da coluna do "?" sobre
a prévia do Standings e a legenda dela (`OverlayConfigPage.xaml:368,434`, `AccBd`) e o nome da sua linha na prévia da
introdução (`AccHi`). No C#, o "alterada" (`ChangedMark.cs:24`) e o realce da frase (`Emphasis.cs:94`) passaram de `AccHi` a
`AppAccHi`.

**C#**

| Arquivo:linha | O que é | Decisão |
|---|---|---|
| `AboutPageViewModel.cs:36,37` `Color.FromRgb` (6) | as cores do avatar do mural | exceção (agora públicas, para o teste do contraste da inicial) |
| `OverlayConfigViewModel.cs:734` `Color.FromArgb` | o fundo do overlay na prévia (`overlayBg` com a opacidade) | exceção (é o overlay) |
| `TrayIcon.cs:115,117` `Color.FromArgb` | o ícone da bandeja (System.Drawing) | exceção |
| `FitOrHide.cs:48` `Brushes.White` | só mede o texto | exceção |
| `OverlayConfigViewModel.cs:155,738` `Brushes.Transparent` | sem fundo | livre |

## Testes novos (`PitWall.App.Tests`, 186 casos, sem janela)

- `ThemeColorGuardTests` (30): a guarda. Procura nos XAML e no C# de `src/PitWall.App` e `src/PitWall.UI` (fora os XAML
  gerados do tema) as cores fixas acima e compara com a lista de exceções, com o número exato e o motivo: uma cor fixa nova
  reprova, e uma exceção que sumiu também. Mais 29 casos que provam a procura (o que ela acha e o que ela deixa).
- `ThemeColorTests` (156): no escuro, cada token novo é a cor fixa de antes (15) e o `AppAcc*` é o `Acc*` de hoje, nos 5
  acentos; no claro, o `AppAcc*` muda; o contraste no claro de cada par usado (126 casos: o acento como texto sobre as 6
  superfícies e o `AppAccBg`, as bordas, o erro, o "Desativar", os selos, o chip "Classe", a caixa e o anel, o `textOff`, a
  melhor volta); os selos "Em breve", "Ativo" e de apoiador, o "Desativar" e a faixa "Agora" montados de verdade, com as cores
  do tema; a inicial do mural legível sobre as 6 cores do avatar; e a prova da conta.
- O `GameStatusPillTests` passou a usar o `Wcag` comum (o mesmo cálculo).

**Sem a correção:** rodei os testes com os 21 XAML e o `ChangedMark`/`Emphasis` da `main` (os tokens, o gerador e o
`ThemeManager` novos) e depois voltei a versão corrigida: falham a guarda (`MainWindow.xaml: AccBg`, o primeiro achado) e os 6
do claro montados (os três selos no laranja, o de apoiador no verde, o "Desativar" e a faixa "Agora"); passam os do escuro (as
cores não mudaram) e os de contraste dos tokens (que não dependem dos XAML).

Contagem: Core 557, Settings 292, Overlays 425, App 530 (eram 344), Connectors.IRacing 118, Online 82, Licensing 38,
Recording 11. Build sem avisos; `dotnet format` sem mudanças nos arquivos tocados.

## O que não deu para medir sem janela

As telas inteiras no claro, nos 5 acentos, e o escuro igual ao de antes, a olho: ficam para a rodada na tela. O escuro igual está
provado token a token (`ThemeColorTests`), mas não pela foto.

## As propostas do `15fe04c`

1. **O acento como linha e ícone no claro.** Ficou `Acc` nos dois temas: o anel e a bolinha do rádio, a borda do item marcado,
   as bordas de foco e de passar o mouse, as setas, a marca do perfil atual, o ícone do Backup. No claro, o `acc` sobre o branco
   tem de 1,9:1 (verde) a 2,9:1 (rosa), abaixo do 3:1 de elemento gráfico. Recomendação: trocar por `AppAccText`.
2. **O `textFaint` claro** (`#8A919D`) tem 2,9:1 sobre o `bg`, contra 4,0:1 do escuro. Recomendação: `#6C7380`.
3. **O `chipSuccessBd` claro** (`#A8DCC0`, da L.25) tem 1,5:1 sobre o branco, mas é decorativo. Recomendação: fica.
4. **O trilho da chave desligada no claro** (`switchOff` `#C9CED6` com o botão branco, 1,6:1).
5. **A sua linha na prévia da introdução** passou a seguir o acento escolhido (antes, sempre laranja).

## As decisões do Guilherme (23/11, "Recomendado")

O Guilherme respondeu "Recomendado" às 5 (`docs/decisoes.md`). Aplicadas na mesma branch, com o escuro igual:

1. **O acento como linha e ícone é o `AppAccText`.** 48 linhas em 12 XAML: o anel e a bolinha dos rádios (`RadioCard`,
   `RadioOption`, os cartões da introdução, da Tela dos overlays e das opções), as bordas do item marcado, de foco e de passar o
   mouse, as setas (`ChevronRight`, a da Ajuda, a seta do desenho nas opções), a marca do perfil atual, o ícone e os pontos do
   Backup, a borda do atalho gravando, a moldura da prévia com o "?" aberto, os ícones do item ativo da navegação e do trilho e a
   barra do subitem ativo. O `Acc` fica só no preenchimento com o `acc-on` por cima (botão principal, chave ligada (até a decisão 6, abaixo), caixas
   marcadas, pílulas escolhidas, o passo atual, o quadrado do logo), com a borda igual ao preenchimento, e na marca da coluna sobre
   a prévia do overlay com a legenda dela. No claro, o acento como linha tem pelo menos 4,6:1 sobre as superfícies e 4,9:1 sobre o
   `AppAccBg`. A guarda passou a reprovar o `Acc` como linha (`Stroke`, `Fill`, `BorderBrush`), com 8 exceções contadas: as 6
   bordas iguais ao preenchimento no `Styles.xaml` e as 2 da marca sobre a prévia.
2. **`textFaint` claro `#6C7380`.** 4,4:1 sobre o `bg` (o escuro tem 4,0:1), 4,8:1 sobre o branco, 4,2:1 sobre `inset` e
   `surface-3`. Onde é usado: o passo que ainda vem na introdução, os textos de exemplo dos campos (busca da Ajuda, chave da
   Ativação), o "⋮⋮" da Ordem das colunas, o link desabilitado, a borda das caixas desmarcadas (compactas, de marcar e de
   cartão) e a barra de rolagem com o mouse em cima. Nada dependia do valor antigo: a barra de rolagem continua do `borderStrong`
   (parada) ao `textFaint` (mouse) e ao `textMuted` (arrastando), cada vez mais escura.
3. **`chipSuccessBd` claro:** fica `#A8DCC0`.
4. **`switchOff` claro `#848B97`** (o mesmo do `controlBd`): 3,4:1 contra o botão branco e a `surface-1/2`, 3,1:1 sobre o `bg`,
   3,0:1 sobre `inset` e `surface-3`. Também é a borda do botão "?" das opções, que fica mais visível. O escuro (`#3A404C`) igual.
5. **A sua linha na prévia** segue o acento: fica.

Testes desta parte (`ThemeColorTests`): o `SwitchOff` escuro igual; os pares do claro do `TextFaint` (sobre `bg`, `surface-2`,
`surface-3`, `inset`, 3:1) e do `SwitchOff` (sobre as cinco superfícies, 3:1); o `textFaint` claro não abaixo do escuro; o trilho
contra o botão branco; o `RadioCard` marcado (anel e bolinha no `AppAccText` no claro e no `acc` de antes no escuro, no laranja e
no verde); a chave desligada com o trilho do tema; e a prova da conta com os valores antigos. **Sem a correção** (os 12 XAML, o
`tokens.json` e o `Light.xaml` do `15fe04c`, com os testes novos): falham 15, a guarda (o `Acc` como linha), os 8 pares
do claro com os cinzas antigos, o `RadioCard` (no Claro + Laranja e no Claro + Verde), o "não abaixo do escuro", o trilho
contra o botão e a chave no claro. Falha também o Escuro + Verde do rádio, por montagem: o host do teste não carrega o acento
verde dos overlays, e o XAML antigo pegava o `Acc` laranja do app; o escuro não muda.

## Revisão 1 (2026-11-23)

O revisor aprovou o `15fe04c` com 1 DEVE e 4 NIT, entregues junto com as decisões acima.

- **DEVE, a sua linha na prévia sem teste.** `The_intro_preview_row_follows_the_accent_like_the_overlay` (laranja e verde): monta
  a linha pelo `PreviewRowTemplate` da `OnboardingWindow`, com o acento nos recursos da janela, e confere o fundo (o `AccColor` a
  0,2), o contorno (o `AccColor` a 0x8C/255) e o nome (`AccHi`). Com os hex de antes no lugar dos pincéis, falha nos dois acentos
  (no laranja também: a cor fixa trazia a transparência na própria cor, e não no pincel).
- **NIT, `0.55`:** o contorno usa `0.549` (0,549 × 255 = 140 = 0x8C, como o `#8CFF6A2B` de antes).
- **NIT, a guarda no C#:** vigia também `Acc` e `AccOn` por nome (com ou sem `Color` no fim), para a interface pegar o acento pelas
  `AppAcc*`; o comentário de linha sai sem cortar os textos (`"pack://…"`) nem os caracteres; e `SystemColors.X` também conta.
  No XAML, `{x:Static Brushes.X}` (e `Colors`, `SystemColors`) também reprova. Oito casos novos que provam a procura.
- **NIT, o par `Text` sobre `ChipSuccessBg`** (a frase da faixa "Agora" e a mensagem de sucesso) entrou no contraste do claro.
- **NIT, o roadmap:** a L.36 volta a `[ ]`, com "falta o teste na tela"; é marcada depois da rodada na tela, num commit só de
  docs.

Contagem: Core 557, Settings 292, Overlays 425, App 564 (530 no `15fe04c`), Connectors.IRacing 118, Online 82, Licensing 38,
Recording 11. Build sem avisos; `dotnet format` sem mudanças nos arquivos tocados.

## A chave ligada e a revisão 2 (2026-11-23)

- **Decisão 6 (Guilherme, 23/11, "Recomendado" à proposta do relatório do `8ea4b68`):** no claro, o botão branco sobre o `acc`
  cheio da chave ligada dava 1,9:1 no verde. O trilho ligado das três chaves (`Switch`, `SwitchRow`, `SwitchCompact`) passou a
  ser o `AppAccText`: no escuro, o próprio acento (igual); no claro, 5,6:1 contra o botão branco e pelo menos 4,6:1 sobre as
  superfícies, nos 5 acentos. A guarda não muda: o trilho é um `Background`, que ela não confere, e nenhuma exceção deixou de
  existir.
- Testes (`ThemeColorTests`): `The_switch_track_on_is_the_accent_of_the_theme` (as três chaves, no claro em laranja, verde e
  violeta, e no escuro em laranja e verde: o trilho é o `AppAccText` no claro e o `acc` de antes no escuro, com 3:1 contra o botão
  e contra o cartão no claro) e, no teste do botão branco, o trilho ligado dos 5 acentos contra ele, com a prova do `acc` verde de
  antes. **Sem a correção** (o `Styles.xaml` do `8ea4b68`): falham os 4 do claro e o Escuro + Verde, este por montagem (o host
  do teste não carrega o acento verde dos overlays; o escuro não muda); passa o Escuro + Laranja.
- **Revisão 2 (do `8ea4b68`, aprovada com 1 NIT):** o componente 3 do `docs/02` dizia só os valores do escuro do trilho; agora
  diz os dois temas, ligada (`AppAccText`) e desligada (`switchOff`, `#848B97` no claro).

Contagem: Core 557, Settings 292, Overlays 425, App 570 (564 no `8ea4b68`), Connectors.IRacing 118, Online 82, Licensing 38,
Recording 11. Build sem avisos; `dotnet format` sem mudanças no arquivo de teste tocado.

## Na tela (2026-11-23)

O testador rodou a conferência na tela no `95e4210`, sem o jogo, com o ambiente de teste de sempre e o "pode rodar e verificar"
do Guilherme de 23/11. As 56 fotos ficaram no scratchpad (`l36`); o log do app ficou sem `[ERR]` nem `[FTL]`.

- **A, escuro + laranja:** OK.
- **B, claro + laranja, as telas principais:** OK.
- **C, claro + Verde, Azul, Rosa e Violeta:** OK.
- **D, de volta ao escuro:** idêntico ao A.

Com isso a L.36 fecha. Ficam só para o olho do Guilherme: o menu de perfil aberto no claro (ficou sem foto), a barra de rolagem
com o mouse em cima, a sua linha na prévia da introdução nos outros acentos e a comparação do escuro com a L.25 a olho.

## Fora do escopo

- Os overlays em jogo e a prévia deles nas telas de configurar (o desenho do overlay, sobre o `previewBackdrop`).
- A medição na tela: nada mexe no loop de 60 Hz (regra 6); a troca de tema monta um dicionário a mais, só ao trocar.
