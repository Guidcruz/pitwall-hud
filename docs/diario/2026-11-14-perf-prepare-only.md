# `perf.ps1 -PrepareOnly`: a pasta da corrida de conferência sem abrir o app (2026-11-14)

Ajuste `ajuste/perf-prepare-only`, em `tools/qa`. Sem caixa no roadmap.

- **O problema:** o passo 2 da corrida de conferência (`tools/qa/README.md`) pede uma pasta de teste com o perfil
  "tudo ligado", o mesmo do `perf.ps1 -Profile all`. Esse perfil só saía do `perf.ps1`, que também abre o app com o
  simulador e apaga a pasta no fim.
- **`-PrepareOnly <pasta>`:** cria a pasta, grava `settings.json` e `profiles\Padrão.json` como o roteiro já montava,
  imprime o caminho e sai. Não abre o app nem o simulador, não define variáveis de ambiente e não apaga a pasta. Não
  confere se o jogo está aberto, porque só grava arquivos: dá para preparar com o iRacing já aberto. `-InputsSplit`,
  `-Overlays`, `-TableHz`, `-ClassTop` e `-DefaultColumns` valem como na medição.
- **Diferenças do perfil de medição:**
  - som do Combustível e do Radar gravados como `false` (`"fuel": { "sound": false }, "radar": { "sound": false }`).
    Já é o padrão dos dois (`FuelSettings.Sound` e `RadarSettings.Sound`), e são os únicos sons de alerta do perfil. O
    `false` explícito vale mesmo se o padrão mudar. A medição normal não muda;
  - `startMinimized: false`. O `startMinimized` só vale com `--autostart` (`App.xaml.cs`), e o `race-launch.ps1` abre
    com `--debug`, então não atrapalhava a busca do "Gravar". Fica `false` para a janela não sumir se alguém abrir de
    outro jeito. Quem minimiza é o `race-launch.ps1`.
- **O que já estava certo:** `showIn: "InCar"` nos 9 overlays é o "Mostrar em: sempre no carro" (`ShowIn.InCar`). No
  Radar isso quer dizer sempre visível no carro, e não só com carro ao lado. O Mapa grava só os `items`, então `view`,
  `shape`, `aheadMeters`, `sideBorder` e `background` caem nos padrões do `TrackMapSettings`: próximas curvas,
  redonda, 400 m, borda ligada e com fundo. O `onboardingDone: true` e o `updates.auto: false` já eram gravados.
- **Segurança:** recusa a pasta de dados real e qualquer pasta dentro dela, nas formas `MyDocuments\PitWallHUD`,
  `%USERPROFILE%\Documents`, `%USERPROFILE%\OneDrive\Documentos` (e `Documents`) e `%OneDrive%\Documentos` (e
  `Documents`). A recusa vem antes de qualquer acesso ao disco. Também recusa uma pasta que já tenha `settings.json`
  ou `profiles\Padrão.json`, a não ser com `-Force`. O pedido falava só do `settings.json`; o perfil entrou junto para
  não sobrescrever o layout de alguém.
- **Conferido sem abrir o app:** numa pasta nova em `%TEMP%`, só `settings.json` e `profiles\Padrão.json` (e a pasta
  `profiles`) foram criados, os dois JSON são válidos, os 9 overlays estão ligados com `InCar`, os sons estão `false`,
  o Mapa está sem os campos novos e as variáveis `PITWALL_*` ficaram vazias. Com um `settings.json` já existente, o
  roteiro recusa e não toca no arquivo nem cria `profiles`. Com `-Force`, grava. As pastas temporárias foram apagadas.
- **Fica com o Guilherme:** o teste da recusa com a pasta real. O hook barrou o comando porque o nome da pasta,
  `PitWallHUD`, é lido como o executável do app, e o subagente não contornou. O comando está no relatório do ajuste.
