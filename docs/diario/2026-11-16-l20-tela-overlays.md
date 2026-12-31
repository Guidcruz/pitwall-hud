# L.20, tela dos overlays (2026-11-16)

Branch `etapa/l20-tela-overlays`, a partir da `main` em `69406e6`. Aprovada pelo Guilherme em 2026-11-16, caminho
completo. A caixa L.20 fica aberta no roadmap até a conferência na tela. Decisões no `docs/decisoes.md` (uma linha com
as do Guilherme e cinco com as propostas da implementação).

## O que mudou, por decisão do Guilherme

### 1. Padrão "Na tela do jogo", e a pergunta uma vez
- `OverlayScreenSettings` no `settings.json` (`overlayScreen`): `mode` (`Game`, o padrão, ou `Monitor`), `monitor` (a
  tela escolhida, guardada como as posições: nome, retângulo e identificador) e `gamePromptDone`.
- A tela que vale (`PlacementMath.TargetMonitor`): a escolhida (desconectada, a principal); em "Na tela do jogo", a da
  janela do jogo (a que tem a maior parte dela, `MonitorOfWindow`); com o jogo fechado, a principal.
- O `OverlayManager` recebe essa tela: quem não tem posição salva nasce nela (antes, sempre na principal). Com isso o
  perfil novo, o "Restaurar padrões" e os pacotes da introdução vão para a tela dos overlays sem código à parte.
- A pergunta (`OverlayScreenService.Poll`, no timer de 500 ms da janela principal, só lendo o estado; uma tentativa a cada 2 s): ao conectar (jogo ao vivo, não gravação),
  procura a janela do jogo até 5 vezes; se o jogo está numa tela e os overlays em outra (a com mais overlays ligados, na
  tela ou pela posição salva), a janela principal mostra a faixa "O jogo está na Tela N. Trazer os overlays para lá?".
  "Trazer os overlays" faz o "Trazer todos" para a tela do jogo; "Agora não" só marca. Não volta depois de responder, do
  "Trazer todos" nem de posições mexidas no modo edição (`OverlayManager.PositionsEdited`). Sem overlay com lugar, não
  pergunta: eles nascem na tela do jogo.

### 2. A escolha na introdução e nas Configurações
- Um controle só, `ScreenPicker` (`ScreenPickerViewModel`): as pílulas "Na tela do jogo" e uma por tela ("Tela 1 ·
  2560×1440 · principal"), a miniatura da disposição (240×110, `ScreenList.Thumbnails`) com a tela que vale no acento e
  um ponto verde na tela do jogo, e a linha do que vale agora. Relê as telas e a janela do jogo quando aparece.
- Introdução: um painel embaixo dos pacotes, no passo "Por onde começar?". Na primeira abertura, com o perfil que acabou
  de nascer, escolher outra tela refaz a escala inicial pela altura dela (`Profile.WithInitialScale`); o "Pronto" ganha a
  linha "Tela dos overlays". Revendo a introdução, a escala salva fica.
- Configurações: grupo novo "Tela dos overlays", o segundo, aberto, com o resumo no cabeçalho ("Na tela do jogo" ou
  "Tela 2 · 5120×1440") e o botão "Trazer todos para esta tela" (a tela que vale agora).
- A escala inicial (`App.NewProfileScale`) é medida na tela dos overlays. Para isso a telemetria passou a nascer antes
  das configurações (só liga depois, como antes): o perfil da primeira abertura pode nascer com o jogo aberto.

### 3. "Trazer todos para esta tela" mantém o desenho
- `PlacementMath.MoveToMonitor`: a fração da área livre em cada eixo (docs/05 §5.23). Canto continua canto, centro
  continua centro, o tamanho acompanha a escala do Windows, e o que não cabe fica dentro da área útil.
- `OverlayManager.MoveAllTo`: sai do modo edição, leva cada overlay com lugar (na tela agora, ou com posição salva, ligado
  ou não), grava a posição nova no perfil e reposiciona. Escala e o resto não mudam. Quem nunca teve lugar nasce na
  posição padrão da tela nova.
- Backup antes, com o mesmo mecanismo do "Restaurar padrões" e do pacote, também na versão gratuita: `BackupKind
  .BeforeScreen`, arquivo `…-antes-da-tela.pwhud`, "Antes de trazer os overlays para a Tela N" em Backups recentes. Se o
  backup falha, nada muda e o app avisa (nas Configurações e na faixa, que fica).

## Escolhas da implementação (propostas)
- **Onde guardar:** `settings.json`, porque é do PC. Não vem ao importar nem ao restaurar um backup (o
  `ImportPlanner.ApplySettings` mantém a atual), continua no "Restaurar padrões". Sem mudar a versão do perfil (fica a v4)
  nem a do `settings.json`; um arquivo de antes fica em "Na tela do jogo" com a pergunta por fazer.
- **O aviso:** faixa na janela principal, como a do lembrete de apoio; nada de caixa `#32770` nem aviso na bandeja (por
  cima do jogo, logo ao abrir). Se a janela está na bandeja, a faixa espera a pessoa abrir.
- **A janela do jogo:** `ITelemetryConnector.FindGameWindow` devolve um `ScreenRect` neutro (nulo por padrão: gravação e
  prévia). No iRacing, `GameWindow`: a janela principal do processo `iRacingSim64DX11`, visível e não minimizada. Só ao
  conectar, quando um overlay sem posição salva aparece (uma vez por leva) e quando a escolha abre; nunca na thread de
  telemetria.
- **A janela simulada:** com `PITWALL_SDK_SUFFIX` definido, o conector procura a janela "PitWallSimGame" + sufixo. O
  `tools/qa/fake-game.ps1 -Monitor <n ou LxA>` abre essa janela no meio da tela escolhida (60 % dela), e o
  `tools/qa/game-screen.ps1` junta a janela, o `SdkSimulator` em `-sim` e o app com três overlays salvos na principal.
- **Numeração:** a principal é a Tela 1, as outras da esquerda para a direita (de cima para baixo no empate). Hoje
  (`Screen.AllScreens` em 16/11) a principal é a 1080p em (0,0), o ultrawide está em (−2903,1080) e a 2K em
  (−2560,−360): a 1080p é a Tela 1, o ultrawide a 2 e a 2K a 3. Nos roteiros, o tamanho (`-Monitor 5120x1440`) é mais
  seguro que o número.
- **"Mexeu nas posições":** mudar posição ou escala no modo edição. O clique para selecionar também passa pelo
  "soltar o arrasto"; ele só conta se a posição ou a escala saiu da guardada para o Ctrl+Z.
- **Mudar a escolha** leva para a tela nova os overlays que estão na tela sem posição salva (`PlaceUnsaved`); os
  salvos ficam.

## Testes
- `OverlayScreenTests` (Overlays, 22): tela da janela, tela que vale, a pergunta (6 casos), a posição relativa (os
  exemplos do docs/05 §5.23 e o Completo de 1080p sem sobreposição no ultrawide), a numeração e a miniatura.
- `OverlayScreenServiceTests` (App, 12): backup antes do "Trazer todos" e nada sem backup; a pergunta uma vez, o sim, o
  não, a busca da janela só nas 5 tentativas depois de conectar (regra 6), sem pergunta com tela escolhida; a tela que
  vale; o "Restaurar padrões" mantendo a escolha; as pílulas e a miniatura; a escala do perfil novo na introdução.
- `OverlayScreenSettingsTests` (Settings, 3) e `BackupTests` (importar não traz a tela de outro PC; o nome do arquivo
  "antes-da-tela").
- `GameWindowTests` (conector, 3): o título do `fake-game.ps1` é o que o conector procura; o nome do processo é o dos
  roteiros; a interface responde nulo por padrão e o conector que sobrescreve responde pela interface.
- `OverlayPacksTests`: o `game-screen.ps1` declara o `$profileSchema`.

## Falta conferir na tela (com o "pode rodar")
1. `edit-mode.ps1 -OnlyGrid -Monitor 1920x1080` e `-Monitor 5120x1440 -Scale 1.15`: a grade e os overlays na tela
   escolhida, "fora da área útil da tela dos overlays: 0", 0 sobreposições, e a principal do Windows sem mudar.
2. A introdução (`app-screens.ps1 -Case intro`, ou à mão numa pasta vazia): o painel da tela no passo 4, a miniatura, a
   troca de tela e o "Tamanho dos overlays" do "Pronto" acompanhando a tela (2K/ultrawide 115 %, 1080p 100 %).
3. Configurações › Tela dos overlays: as pílulas, a miniatura com a tela certa em destaque, a linha do que vale.
4. "Trazer todos para esta tela": os overlays na tela nova com o desenho mantido, o backup em Backups recentes.
5. `game-screen.ps1 -GameMonitor 5120x1440` e depois com `-Answer`: a faixa, e os três overlays no ultrawide.

## Depois da revisão (2 DEVE e 4 NITs)
- **"Desconectada" pela busca, não pelo tamanho.** O seletor dizia "Tela escolhida desconectada" quando a tela escolhida
  mudava de resolução, mesmo com o `ResolveMonitor` achando a tela pelo identificador ou pelo nome (e os overlays indo
  para ela). Agora `PlacementMath.FindMonitor` faz as mesmas buscas sem cair na principal e devolve nulo só quando
  nenhuma acha a tela; o `TargetMonitor` e o seletor usam ele. Testes `Same_screen_at_another_resolution_is_still_the_chosen_one`,
  `Picker_keeps_the_chosen_screen_after_a_resolution_change` e `Picker_says_when_the_chosen_screen_is_gone`.
- **Backup depois de sair do modo edição.** O "Trazer todos" gravava o backup e só então saía do modo edição, e o que a
  pessoa tinha acabado de arrumar ficava fora do backup. Agora: sair do modo edição (`OverlayScreenService.ExitEditMode`,
  que grava as posições no perfil), backup, mover. O teste `Bring_all_backs_up_first_then_moves_and_stops_the_question`
  confere a ordem e que o backup tem a posição arrumada.
- NITs: a pergunta passa a ser conferida no timer de 500 ms que o `MainViewModel` já tinha (uma tentativa a cada 4
  conferências, `PollsPerAttempt`; o timer de 2 s do `App` saiu); o perfil que nasce na abertura usa o
  `SettingsStore.LastApp` (o `settings.json` já lido) em vez de reler o arquivo; o texto da faixa acompanha a troca de
  idioma; a miniatura sem tela (ou com tamanhos zerados) fica vazia em vez de estourar o índice
  (`Picker_without_screens_has_no_thumbnail`).

## Conferência na tela, primeira rodada (Orquestrador, `7d8ecad`)
Duas telas ligadas: a 1080p principal em (0,0) e o ultrawide em (−3187,1080); a 2K desligada.
- `edit-mode.ps1 -OnlyGrid -Monitor 5120x1440 -Scale 1.15 -Pack Complete`: OK (0 fora da área útil, 0 sobreposições,
  a principal não mudou). `-Monitor 2560x1440` respondeu "0 telas com esse tamanho", certo.
- `game-screen.ps1 -GameMonitor 5120x1440 -Answer`: FALHOU, a faixa não apareceu. Dois erros do roteiro, nenhum do app:
  - o perfil gravava `"showIn": "Always"`, que não existe (os valores são `InCar`, `QualifyAndRace`, `RaceOnly`…). O
    perfil não abria, e o app criou um do zero ("Perfil novo" no log, "1 de 9 ativos"): só o Standings, sem posição
    salva. Agora `InCar`, e o teste `Qa_scripts_write_show_in_values_that_exist` confere os valores de todos os roteiros;
  - o `fake-game.ps1` nem abria: o `Start-Process` do PowerShell 5.1 junta os argumentos sem aspas, e o caminho do
    repositório tem espaço, então o `-File` recebia só "…\Projetos". Sem a janela, o conector não achou o jogo (o log não
    teve "Jogo na tela"). Agora o caminho vai entre aspas, e o roteiro espera a janela "PitWallSimGame-sim" (até 20 s)
    antes de abrir o app.
- Mesmo com o perfil novo, a faixa não devia aparecer: o Standings, sem posição salva, nasce na tela do jogo quando o jogo
  já está aberto, e sem o jogo achado não há o que perguntar. É a regra "sem overlay com lugar, não pergunta".
- O roteiro agora para cedo e diz por quê ("janela de mentira NÃO abriu", "perfil do roteiro lido: NÃO"), confere as
  posições salvas no perfil depois do "Trazer" (não só as janelas) e, na falha, guarda o log, o `settings.json`, o perfil
  e a saída da janela de mentira em `gamescreen-falha-<data>`, dentro de `-S`.

## Conferência na tela, segunda rodada (`a06a5f8`)
2K principal em (0,0), ultrawide em (−343,1440). O `fake-game.ps1` abriu a janela (a saída dele diz isso), mas o
`game-screen.ps1` não a achou em 20 s e parou antes de abrir o app. O erro era do roteiro: ele chamava o
`FindWindowW($null, …)` direto do PowerShell, e o PowerShell troca o `$null` de um parâmetro `string` por `""`; o
Windows procurava a classe `""` e não achava nada. Conferido sem abrir janela, com a "Program Manager" do Explorer: pelo
PowerShell com `$null`, 0; com `[NullString]::Value` ou pelo C# com `null`, a janela. O conector do app é C# e passa
`null` de verdade, então ele acha a janela.
- O roteiro agora procura pelo C# (`SimGameWindow`), com as mesmas condições do conector (`GameWindow.Find`): título,
  visível, não minimizada e com tamanho; diz o retângulo e a tela da janela e confere que é a do jogo.
- Depois da faixa, confere a prova de que o conector do app achou o jogo: a linha "Jogo na tela <tela>" do log, com a
  tela do jogo.
- A saída do `fake-game.ps1` redirecionada sai em UTF-8 ("até" saía "at‚").
- `GameWindowTests` cobra a busca pelo C#, sem `FindWindowW($null`, e a conferência do log.

## Conferida na tela (Orquestrador, `a191a04`)
- `edit-mode.ps1 -OnlyGrid -Monitor 5120x1440 -Scale 1.15 -Pack Complete`, com a 1080p como principal: OK.
- `edit-mode.ps1 -OnlyGrid -Monitor 1920x1080 -Pack Essential`, com a 2K como principal: OK, 0 sobreposições e 0 fora
  da área útil.
- `game-screen.ps1 -GameMonitor 5120x1440 -Answer`: OK de ponta a ponta (a faixa, o conector achou o jogo, 3 de 3
  janelas e posições na tela do jogo, 1 backup, a faixa sumiu).
- `app-screens.ps1 -Case intro`: 25 passos OK, com o painel da tela e a miniatura certos e "Tela dos overlays: Na tela do
  jogo" no "Pronto".

A caixa L.20 fecha no roadmap.

### Achados para depois (sem corrigir aqui)
- O passo 4 da introdução, com o painel novo, precisa de rolagem na janela da introdução (1100×720): o título "Por onde
  começar?" fica cortado em cima. Para ver no redesenho das telas.
- As Configurações com a miniatura e o botão "Trazer todos" não foram fotografados por roteiro: ficam como passo manual
  no `tools/qa/README.md` (Passos manuais › "Configurações › Tela dos overlays").
- A margem que cresce com a tela no "Trazer todos" (32 px em 1920 viram ~100 no ultrawide) ficou visível na rodada e
  continua como proposta no `docs/decisoes.md`, para o Guilherme decidir (a alternativa é manter a distância até a borda
  mais perto).
