# Testes de alocação instáveis: a coleta concorrente (2026-11-19)

Branch `etapa/testes-alocacao`, a partir da `main` em `dbb9558`. Aprovado pelo Guilherme em 2026-11-18 ("pode
começar"), caminho completo. Só testes e configuração dos projetos de teste; `src/` não foi tocado.

## O problema
Os testes de "não aloca" do `PitWall.Core.Tests` falhavam de vez em quando, sempre na solução inteira, e passavam
isolados: `DeltaNumberTests`, `RadarApproachTests`, `ShiftLightTests` ("Expected 0L, found 4000L"),
`RelativeCalculatorTests` e outros. O `ActivationPageTests.Other_pcs_are_numbered_from_one_when_this_pc_is_not_in_the_list`
(App) também já tinha falhado, por outro motivo (abaixo).

## A causa dos testes de alocação
- **Não era alocação do código.** Com a sonda instrumentada (bytes de cada tentativa, coletas no meio, thread, tempo;
  só numa cópia no scratchpad), as janelas com bytes > 0 eram sempre a primeira tentativa, a mesma thread, e os valores
  ficavam entre 368 e 8.096 bytes, todos abaixo de 8 KB, o tamanho do bloco que a thread recebe para alocar (o
  contexto de alocação). Nenhuma segunda tentativa passou de 0, mesmo com 11 coletas no meio.
- **Hipóteses descartadas pela medição:** a troca de thread (o teste é síncrono: a thread era a mesma em todas as
  janelas); o JIT e a compilação em camadas (com `DOTNET_TieredCompilation=0` e o trecho medido preparado antes com
  `RuntimeHelpers.PrepareDelegate`, ainda 6 janelas com bytes em 15 rodadas, até 7.824 bytes sem coleta nenhuma
  contada); a medição do processo inteiro (a sonda já mede por thread desde 2026-11-15).
- **A causa: a coleta concorrente do .NET 10.** Cada coleta de fundo (gen2, disparada por outra thread) descarta o
  contexto de alocação das threads sem descontar do contador delas a parte que não foi usada, e o
  `GC.GetAllocatedBytesForCurrentThread` sobe até ~8 KB sem nada alocado. Provavelmente é o dotnet/runtime#134724
  (não conferido: o número e o estado da correção vieram de uma busca na web e não foram confirmados); o comportamento
  foi medido aqui no 10.0.12 em Windows x64, o runtime deste PC. Na solução inteira, os outros testes do Core alocam e
  disparam coletas de fundo; isolado, quase não há coleta.
- **Prova direta:** um teste novo mede janelas vazias (só `Thread.SpinWait`) enquanto outra thread aloca e pede
  coletas gen2 não bloqueantes. Com a coleta concorrente ligada: 64 de ~12.500 janelas com bytes, até 8.128 bytes, em
  1 s, três vezes seguidas (~1 janela por coleta de fundo). Desligada (`DOTNET_gcConcurrent=0`): 0 em ~1.100 janelas e
  ~1.000 coletas gen2, três vezes.
- **A/B na solução inteira** (sonda instrumentada, 15 rodadas cada): coleta concorrente ligada, 8 rodadas com falha;
  desligada, 0 falhas e 0 janelas com bytes em 165.

## A causa do `ActivationPageTests`
- Até a L.21, as classes de teste do App rodavam em paralelo, e o `HelpPageTests` e o `OverlayScreenServiceTests`
  chamavam `Loc.Instance.SetCulture`. O `Loc` é um só no processo e avisa todas as telas vivas: o
  `ActivationPageViewModel` refaz a lista de PCs (`Machines.Clear()` e `Add`) na thread de quem trocou o idioma,
  enquanto o teste lia a mesma lista.
- **Reproduzido** no código de antes da L.21 (`759badd^`, cópia no scratchpad): um teste que troca o idioma noutra
  thread enquanto monta a tela falhou 7 vezes em 300 ("Collection was modified"). As 60 rodadas só do App, no mesmo
  código, não falharam: a corrida é estreita.
- **Já corrigido na `main`** pela L.21 (`759badd`): as classes que trocam o idioma, leem textos ou montam telas ficam
  na coleção "Loc", que não roda junto. Na `main` atual, 60 rodadas só do App: 0 falhas.
- **Guarda nova:** `LocCollectionTests` lê os testes do App e reprova a classe que usa `Loc.Instance`, monta um
  ViewModel ou usa o `WpfHost` fora da coleção. No código de antes da L.21 ela falha; na `main`, passa.

## O que mudou
- `Directory.Build.props`: os projetos `.Tests` rodam com `ConcurrentGarbageCollection=false` (vai para o
  `runtimeconfig.json` de cada um como `System.GC.Concurrent: false`). O `PitWallHUD.runtimeconfig.json` do app não
  mudou: o app continua com a coleta concorrente.
- `AllocationProbe.EnsureExactCounter()`: reprova, com a explicação, se o processo de teste estiver com a coleta
  concorrente (o runtime informa `GCLatencyMode.Batch` só sem ela). Roda no começo de todo `FewestBytes` e antes da
  medição direta do `InputsRpmBarTests`, que exige 0 sem a sonda.
- `AllocationProbeTests`: dois testes novos, o do modo do processo e o das janelas vazias com coletas gen2 noutra
  thread (20 coletas, ~0,3 s).
- `LocCollectionTests` (App), acima.
- O orçamento não mudou: os tetos, as 3 tentativas e o 1 KB da sonda ficam iguais; nenhum teste passou a aceitar
  alocação.

## Por que a medição continua pegando alocação de verdade
- O contador é o mesmo (`GC.GetAllocatedBytesForCurrentThread`, por thread). O que mudou é o tipo de coleta: com ela
  bloqueante, a coleta desconta a sobra do contexto antes de descartá-lo, e o contador fica exato. A coleta concorrente
  muda quando o lixo é recolhido, não o que o código aloca.
- `AllocationProbeTests.Catches_an_allocation_in_every_frame` continua passando (100 objetos por quadro aparecem).
- Mutação (desfeita antes do commit): no `ShiftLightTests.Sixty_hz_frames_do_not_allocate`, um `new object()` guardado
  num campo a cada 600 quadros (34 em 20.000) fez o teste falhar com 816 bytes (34 × 24).
- Religando a coleta concorrente (`DOTNET_gcConcurrent=1`), os 5 testes do `AllocationProbeTests` falham: o do modo, o
  das janelas vazias (8.080 bytes) e os três da sonda, pelo `EnsureExactCounter`.

## Séries (`dotnet test PitWallHUD.sln --logger trx`, `.trx` no scratchpad `alloc\`)
| Série | Código | Rodadas | Rodadas com falha | Testes que falharam |
|---|---|---|---|---|
| Antes | `main` (`dbb9558`) | 15 | 1 | `RelativeCalculatorTests.Empty_rows_and_lap_colors_do_not_allocate` (4.792 bytes) |
| Antes, com carga (duas soluções juntas) | `main` | 30 (15 + 15) | 5 | `DeltaNumberTests` (4.192), `ShiftLightTests` (2.432), `RadarApproachTests` (2.688 e 2.712), `RelativeCalculatorTests` (5.872) |
| Depois | esta branch | 15 | 0 | — |
| Depois, com carga (duas soluções juntas) | esta branch | 30 (15 + 15) | 0 | — |

Todas as rodadas executaram todos os testes (1.519 antes, 1.522 depois).

## Pendências e propostas
- Proposta: com o contador exato, a tolerância da sonda (3 tentativas, 1 KB numa tentativa descartada) pode ficar
  mais rígida (por exemplo, toda tentativa com 0). Fica para decidir depois de mais rodadas sem falha.
- A proposta aberta de levar o `SnapshotAllocationTests`, o `SessionInfoCacheTests` e o `InputsRpmBarTests` para a
  sonda (2026-11-15) perde o motivo (a tolerância a um ruído de uma vez só): o ruído era este. Proposta: fechá-la.
- Critério para tirar a opção dos testes (junto com o `EnsureExactCounter`): o
  `AllocationProbeTests.Empty_windows_while_another_thread_collects_gen2_count_zero_bytes` passar com a coleta
  concorrente ligada (`DOTNET_gcConcurrent=1`), depois de uma atualização do runtime.
- Registrado no roadmap (correções da revisão): as duas propostas acima e a mesma corrida do `Loc` no
  `PitWall.Overlays.Tests` (fora deste item). A revisão contou 7 classes; na minha conferência, as 6 que chamam
  `SetCulture` (direto ou pelo `OverlayText.OnSta`) já estão na coleção "Loc" sem paralelismo, e 3 fora dela usam
  tipos que leem textos (`OverlayTypographyTests`, `RadarOverlayTests`, `SampleRaceTests`). A proposta pede conferir a
  lista.

## Correções da revisão (segundo commit)
- O número da issue passa a "provavelmente o dotnet/runtime#134724 (não conferido)" no código, na nota, no
  `decisoes.md` e no roadmap; o critério para tirar a opção é o teste das janelas vazias.
- `docs/01` §Desempenho diz que os testes de alocação rodam sem a coleta concorrente, e por quê.
- `GcBudgetConfigTests`: o `configProperties` do `PitWallHUD.runtimeconfig.json` não pode ter `System.GC.Concurrent`
  (se a opção vazar para o app, o teste reprova).
- `LocCollectionTests` procura também nas subpastas do projeto, sem `bin` e `obj`.
