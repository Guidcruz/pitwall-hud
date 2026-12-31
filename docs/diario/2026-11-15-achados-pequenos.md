# Os quatro achados pequenos da L.6 (2026-11-15)

Branch `etapa/achados-pequenos`, criada da `main` em `7125192`. São os quatro itens que a parte 3 da L.6
([nota](2026-11-15-qa-restantes.md)) deixou em "Depois da 0.1.0" no roadmap. Nada foi aberto na tela: nem o app, nem
os roteiros, nem o servidor falso.

- **(a) Nome de arquivo com `<` e `>` no diagnóstico.** O `DiagnosticReport` gravava `profiles/Perfil do <nome>.json`:
  o marcador do filtro de dados pessoais entrava também no nome do arquivo, e o Windows não extrai `<` nem `>` (o
  `ZipFile` do .NET Framework abria o `.zip` com 0 entradas). Agora o nome passa pelo `Redactor.ApplyToFileName`: o
  mesmo filtro e, no que sobra, `<`, `>`, `:`, `"`, `/`, `\`, `|`, `?`, `*` e os caracteres de controle viram `_`. O
  perfil sai como `Perfil do _nome_.json`, e um perfil com o usuário do Windows como `GT3 do _usuario_.json`. A lista é
  a do Windows, fixa, e não a do sistema que monta o `.zip`: quem extrai é o Windows. O conteúdo continua com `<nome>`.
  - Testes novos: `DiagnosticReportTests.Every_file_name_can_be_extracted_on_Windows` (cada parte do caminho, sem os
    caracteres proibidos nem controle) e `The_profile_file_name_uses_a_marker_valid_on_Windows_and_the_content_keeps_the_original`;
    `RedactorTests.File_name_gets_a_marker_valid_on_Windows` (4 casos). Os dois do diagnóstico falharam com o código
    antigo ("'profiles/Perfil da <nome>.json' precisa ser um nome válido no Windows") e passam agora.
  - `tools/qa/app-screens.ps1`, caso `feedback-server`: um passo novo, "nomes válidos no Windows, com o perfil 'Perfil
    do _nome_.json'". O leitor próprio de `.zip` (`Q66Zip`) fica: um nome inválido de novo aparece nesse passo, e não
    como lista vazia. O comentário dele e o cabeçalho do caso foram atualizados; o `tools/qa/README.md` e o `docs/10`
    (o item do diagnóstico) dizem que os nomes são conferidos.
- **(b) O teste instável do `PitWall.Core.Tests`.**
  - **Não reproduziu:** 20 rodadas de `dotnet test tests/PitWall.Core.Tests` (484/484 em todas) e 10 de
    `dotnet test PitWallHUD.sln` (a condição das falhas de hoje; 484/484 em todas). Três instâncias do Core ao mesmo
    tempo não rodaram: o hook barrou o `&` do shell, e não tentei outro caminho.
  - **Qual era:** as duas rodadas 483/484 de hoje só guardaram o resumo, sem o nome. Mas as saídas das tarefas desta
    sessão guardam outras falhas do mesmo tipo:
    - `DeltaNumberTests.Thirty_hz_frames_with_the_same_hundredth_do_not_allocate` com **64 bytes**, às 11:05, depois do
      commit do teste (10:57) e sem mudança nele desde então, rodando com os outros projetos;
    - `RaceTrackerTests.Update_does_not_allocate_between_publishes`, numa rodada da solução às 10:17.

    Os dois são testes de alocação (`GC.GetAllocatedBytesForCurrentThread` igual a 0).
  - **Os candidatos lidos:**
    - O Core não tem relógio (o `RaceFuelRecorder` recebe o relógio; os testes passam uma data fixa), threads, estado
      estático mutável nem arquivos, e os testes do Core também não.
    - O que depende do processo são os 7 testes de alocação: `PlayerLapTracker`, `LapDeltaTracker`, `RaceTracker`,
      `RelativeCalculator`, `DeltaNumber`, `TableSessionRules` e `ShiftLight`.
  - **Por quê:** o `DeltaNumberTests` já aquecia 100 quadros antes de medir, e 64 bytes de uma vez só, em 20.000
    chamadas, não é alocação por quadro: uma alocação por quadro daria pelo menos 20.000 × 24 bytes. É o runtime
    alocando uma vez no meio do trecho medido. Os candidatos dependem do tempo, por isso só aparecem com a máquina
    carregada (os 8 projetos de teste rodando juntos):
    - a promoção de nível do JIT (tiered compilation e OSR, com o atraso de 100 ms);
    - ou algo de primeira vez no processo que outra classe de teste, em paralelo, às vezes faz antes.

    Não deu para provar qual, sem reproduzir.
  - **Correção (nos testes, sem lógica do Core):**
    - `tests/PitWall.Core.Tests/AllocationProbe.cs`: `FewestBytes(arrange)` chama `arrange` (monta e aquece o
      cenário, fora da medição), mede o trecho que ela devolve e repete até 3 vezes, com o cenário montado de novo;
      vale a menor medição e para na primeira que dá 0.
    - Uma alocação por quadro aparece nas três; uma de uma vez só, não. Os 7 testes de alocação passaram a medir por
      ele, com o mesmo cenário e o mesmo aquecimento. O do `PlayerLapTracker` monta um rastreador novo por tentativa,
      com os mesmos quadros do `Frame` da classe.
    - `AllocationProbeTests`: pega `new object()` em cada quadro (as 3 tentativas) e não falha com 64 bytes de uma vez
      só na primeira.
    - Conferido também com uma alocação de 24 bytes posta de propósito no `CachedText.Get` e no
      `PlayerLapTracker.Update` (desfeita depois): `DeltaNumberTests` falhou com 480.000 bytes e `PlayerLapTrackerTests`
      com 14.400 (600 quadros × 24).
    - Depois: 20 rodadas do Core com 486/486.
  - **Fora do escopo:** os testes de alocação dos outros projetos medem do jeito antigo e podem ter o mesmo ruído:
    - `PitWall.Connectors.IRacing.Tests`: `SnapshotAllocationTests` e `SessionInfoCacheTests`;
    - `PitWall.Overlays.Tests`: `InputsRpmBarTests`.

    Ficam como proposta.
- **(c) Nomes repetidos em `map-shot.ps1` e `startup-failure.ps1`.** Os dois eram de propósito, sem defeito, mas
  o `dry-check.ps1` acusava os dois:
  - `$Replay` era reatribuído com o caminho resolvido;
  - `$Data` vazio virava a pasta temporária.

  Agora são `$replayFile` (o caminho completo, para o `--replay`) e `$dataDir` (a pasta de dados do app, a de `-Data` ou
  a temporária, a que o `finally` apaga). O `dry-check.ps1` sem `-Files` dá `RESULTADO: OK` nos 19 roteiros;
  `ensure-bom.ps1` sem nada a corrigir. Os roteiros não rodaram.
  - **Achados, fora do escopo (proposta):**
    - o `startup-failure.ps1 -Data <pasta>` não confere se a pasta é a de dados real, como o `map-shot.ps1` confere;
    - no `map-shot.ps1`, essa conferência usa `[IO.Path]::GetFullPath` no caminho como foi digitado, que resolve um
      caminho relativo pela pasta do processo, e não pela do PowerShell (a do `Resolve-Path`).

    Conferir o caminho já resolvido, nos dois, fecha isso.
- **(d) O `tools/FakeSupportServer`:**
  - **Upload:** o `PUT /feedback/upload/{nome}` só aceita os nomes que o `upload-url` emitiu (404 nos outros) e até
    10 MB, contados no que chega, e não só pelo `Content-Length` (413 acima).
  - **400 no `POST /feedback`:** um `title` ou `body` que não é texto (número, lista, nulo) ou um corpo que não é objeto
    dá 400, e não mais a exceção do `GetString` (500). O `diagnostic_path` que não é texto não derruba o log. O
    `upload-url` com `size` fracionário também dá 400 (o `FormatException` passava).
  - **Pasta:** escolhi a opção `--out <pasta>`, com padrão `pitwall-fake-feedback` na pasta temporária do Windows, e
    não o `.gitignore`. Rodado da raiz do repositório, o servidor gravava `feedback\` dentro dele; o `.gitignore` só
    esconderia os arquivos e, com o `core.ignorecase` do Windows, esconderia também uma pasta `Feedback/` de código no
    futuro. O servidor diz a pasta ao abrir. O `app-screens.ps1` passa `--out` com o `work\feedback` que ele já lê.
  - O servidor falso não tem projeto de testes, e rodar o servidor estava fora deste pedido: as mudanças só foram
    compiladas (sem avisos). Conferir na próxima rodada do `app-screens.ps1 -Case feedback-server`.
- **Também:** três linhas no `docs/decisoes.md` (o marcador no nome do arquivo, o `AllocationProbe` e o `--out`), os
  quatro itens marcados em "Depois da 0.1.0" no roadmap. Nenhum texto de interface mudou.
- **Conferido:**
  - `dotnet build PitWallHUD.sln`: 0 avisos;
  - `dotnet test PitWallHUD.sln` verde: Core 486, Settings 175, Overlays 268, Connectors.IRacing 115, Online 82,
    Licensing 38, App 13, Recording 11;
  - `dotnet format --verify-no-changes` nos `.cs` tocados.
- **Na tela, quando rodar:** `app-screens.ps1 -Case feedback-server` (o passo novo dos nomes e o servidor com `--out`).

## Revisão do `f344717` (APROVADO, com 1 DEVE e 3 NIT), num commit à parte

O testador deu PASSOU SEM A TELA (o Core 10 vezes seguidas, 486/486).

- **DEVE, as propostas no roadmap.** Entraram em "Depois da 0.1.0":
  - aberta: os testes de alocação fora do Core medirem pelo `AllocationProbe`;
  - feitas agora: as duas de pasta real (abaixo), por tocarem a regra 9;
  - aberta, nova: a mesma troca no `IsRealData` do `app-screens.ps1` e do `activation.ps1`, que também passam o caminho
    digitado ao `[IO.Path]::GetFullPath`.
- **A pasta de dados real no `map-shot.ps1` e no `startup-failure.ps1`.** Os dois têm agora as funções `FullPath` e
  `IsRealData`, no estilo do `app-screens.ps1`:
  - `FullPath` resolve pelo PowerShell (`GetUnresolvedProviderPathFromPSPath`, como o `perf.ps1`): um relativo vale a
    partir da pasta atual do PowerShell, a do `Resolve-Path`, e serve também para um caminho que ainda não existe (o
    caso "nodir" do `startup-failure`). Num drive que o PowerShell não conhece, um caminho absoluto ainda é resolvido
    pelo `GetFullPath`; o que não dá para resolver é recusado.
  - As quatro escritas da pasta real (Documentos do Windows, `OneDrive\Documentos`, `OneDrive\Documents` e
    `Documents`), e não só a de Documentos.
  - O `map-shot.ps1` confere `-Root`, `-S`, `-Replay` e `-TrackMaps` (antes, só os dois últimos). O `startup-failure.ps1`
    confere `-Root`, `-S` e `-Data` (antes, nada) e abre o app com o `-Data` já resolvido, o mesmo caminho conferido.
  - **Teste seco** (no scratchpad, com `-File`): o teste extrai do roteiro, pelo parser, só a lista e as duas funções,
    sem rodar o roteiro. Foram 13 casos, `RESULTADO: OK` nos dois roteiros:
    - a pasta real e o que fica dentro dela, em maiúsculas, com barra no fim e com `~`, dão verdadeiro;
    - `PitWallHUD-old`, a pasta temporária e o vazio dão falso;
    - um caminho absoluto num drive que não existe dá falso e é resolvido;
    - com o PowerShell em Documentos e o processo na pasta do repositório, `PitWallHUD`, `PitWallHUD\logs` e
      `.\PitWallHUD` dão verdadeiro. A conferência antiga daria falso no primeiro: o defeito era real.
  - `dry-check.ps1` sem `-Files`: `RESULTADO: OK` nos 19 roteiros; `ensure-bom.ps1` sem nada a corrigir.
- **NIT, o `AllocationProbe`.** Uma tentativa descartada acima de 1 KB (`OneTimeNoiseBytes`) agora reprova: o probe
  devolve os bytes dela. Assim, um trecho que aloca muito só na primeira vez e guarda o resultado em estado estático não
  passa por ruído (o visto foi de 64 bytes). Teste novo: `A_large_allocation_in_a_discarded_attempt_still_fails` (2 KB
  só na primeira tentativa).
- **NIT, nomes repetidos no diagnóstico.** Dois perfis que viram o mesmo nome depois do filtro geravam duas entradas
  iguais no `.zip` (já acontecia antes, com `<nome>`). Exemplos: "Perfil da Marina" e "Perfil da Costa", e também
  "perfil da Marina Costa", que só difere em maiúsculas. Agora:
  - os perfis vão na ordem dos nomes de arquivo, sem diferenciar maiúsculas;
  - um nome que se repete, também sem diferenciar maiúsculas (o Windows não diferencia ao extrair), ganha " (2)",
    " (3)"…
  - Teste novo: `Profiles_with_the_same_name_after_the_filter_get_a_number`, com os três perfis acima. Ele falhou sem o
    sufixo e passa com ele.
- **NIT, o servidor falso.** Sem `--out`, ele grava numa subpasta nova a cada execução
  (`pitwall-fake-feedback\AAAAMMDD-HHMMSS-xxxxxxxx`, na pasta temporária): os números recomeçam e não sobrescrevem a
  rodada anterior.
- **Conferido:**
  - `dotnet build PitWallHUD.sln`: 0 avisos;
  - `dotnet test PitWallHUD.sln` verde: Core 487, Settings 176, Overlays 268, Connectors.IRacing 115, Online 82,
    Licensing 38, App 13, Recording 11;
  - `dotnet format --verify-no-changes` nos `.cs` tocados.
