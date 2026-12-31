# Memória no jogo: o SessionInfo reenviado a cada 5 s (2026-11-14)

Etapa `etapa/memoria-sessioninfo`, aprovada pelo Guilherme em 2026-11-14. Saiu da corrida de conferência em Oulton
Park (Release, 33 pilotos): memória de 88/107/127 MB no jogo, contra 67/70/77 MB no simulador, e a regra 6 pede
menos de 80 MB com 32 carros. Sem caixa própria no roadmap (ver "Pendências").

## O que a investigação achou
- O jogo publicou um YAML novo **259 vezes em 30 minutos**, 198 na corrida: um a cada ~5 s. O `SdkSimulator`
  publicava uma vez só, e por isso o custo não aparecia nas medições sem o jogo.
- Cada troca fazia o parse do YAML inteiro (`Sanitize` com regex por linha e YamlDotNet): 4,4 / 5,4 / 6,1 MB alocados
  com YAMLs de 58 / 71 / 81 KB, em 11 a 31 ms, **na thread de telemetria de 60 Hz** (1 ou 2 quadros perdidos a cada
  ~5 s). Somavam-se as strings do YAML cru e do `Sanitize`, que iam para o LOH a cada vez.
- A rajada de 6 MB passa do orçamento da gen0 (5 MB, L.8): o parse era interrompido por uma coleta que levava a árvore
  do YAML para a gen1/gen2, e o heap subia para 40–46 MB até a próxima coleta completa.
- **251 de 258 trocas davam um `SessionInfo` idêntico**, só com a `Version` diferente. O que cresce e muda no YAML são
  `ResultsPositions`, `CarSetup`, `CameraInfo`, as temperaturas da pista e os contadores de incidente.

## O que mudou (o que é do iRacing fica no conector, regra 2)
1. **Recorte antes do YamlDotNet** (`Session/SessionInfoYamlFilter.cs`). O YAML é decodificado do Latin-1 num buffer
   reaproveitado e recortado linha a linha com spans, sem regex nem `ToString()` por linha, só com as chaves que o
   `SessionInfoDocument` lê. A árvore de chaves sai por reflexão das próprias classes do documento, então campo novo
   lá entra no recorte sozinho. Os textos livres saem já entre aspas (o que o `Sanitize` fazia). Um item de lista que
   começa por uma chave que não lemos continua um item à parte. O YAML de 81 KB vira 17 KB.
2. **Recorte igual, mesma instância** (`SessionInfoCache`). O recorte novo é comparado com o anterior, texto inteiro;
   foi escolhido em vez de um hash por ser exato e também não alocar. Se for igual, nada mais é feito: sem parse, sem
   `Build`, e a **mesma instância** de `SessionInfo` segue. O `RecordingWriter` compara por referência, então o
   `.pwrec` não ganha outra sessão a cada 5 s. O `TelemetryService` gravava o `.sessionN.yaml` quando a `Version`
   mudava; como a `Version` agora é a do YAML que deu a sessão, e a troca de sessão sem mudança no recorte não a muda
   (o recorte da quali e o da corrida em Oulton Park são iguais), ele passou a decidir pelo objeto: um
   `SessionInfo` novo, comparado por referência, grava (`SessionYamlFiles`, no App; revisão, abaixo). O `FuelViewModel` e o
   `SessionViewModel` também comparam a sessão por referência e deixam de refazer as contas dela a cada 5 s. O
   `RaceTracker` só olha `SubSessionId` e `SessionNum` e não muda.
3. **Parse fora da thread de telemetria.** Um recorte novo vira um pedido de parse numa thread do pool. O snapshot
   segue com o último `SessionInfo` pronto até o novo chegar (no teste, em poucos ms). Há um parse por vez; um pedido
   novo substitui o que esperava, e o mais novo vence. O `Reset` (o conector reabre a memória do jogo) troca a
   "época" e descarta o pedido pendente e o resultado de um parse em andamento. A troca de sessão (`SessionNum`)
   remonta a sessão na hora, a partir do documento já lido: o cabeçalho das sessões não muda durante o evento. **Só o
   primeiro YAML depois de abrir a memória é lido na hora**, para o primeiro snapshot já ter pista, pilotos e classes.
   Antes, o parse do YAML inteiro também acontecia aí; agora é o do recorte, de ~8 ms. Se o YAML vier inválido,
   continua valendo a última versão boa (docs/11).
4. O `SdkReader.ReadSessionInfoYaml()` (que devolvia uma string) deu lugar a `SessionInfoBytes()`, os bytes direto
   da memória. O `Sanitize` com regex saiu da produção e ficou nos testes como referência do caminho antigo
   (`SessionYamlSamples.LegacySanitize`).
5. **Efeito colateral bom:** um texto quebrado numa seção que o app não lê (câmeras, rádio, acerto) não derruba mais o
   YAML inteiro (teste `Broken_text_in_a_section_we_do_not_read_no_longer_breaks_the_session`).

## Números (testes, YAML de 81 KB da corrida, 33 carros)
| Caminho | Antes | Depois |
|---|---|---|
| Reenvio com a mesma sessão (251 de 258 no jogo) | parse inteiro: 5,99 MB, 29–36 ms, na thread de 60 Hz, mais as strings no LOH | **0 bytes** (em Release, 0 a 237 bytes, esporádicos, do runtime); nenhum parse |
| Reenvio com mudança (7 de 258) | o mesmo de cima | parse do recorte (17 KB): **1,12 MB em ~8 ms**, fora da thread de telemetria, mais duas strings (o recorte e o YAML cru, para o gravador) |
| Quadro do conector (`SnapshotAllocationTests`, 32 carros) | 5,39 KB | 5,39 KB (teto 8 KB) |

Tetos novos (proposta, nos testes): reenvio igual ≤ 1 KB (`SessionInfoCacheTests.MaxBytesPerUnchangedResend`); parse
do recorte ≤ 2 MB e menos de um terço do parse inteiro (`MaxBytesCroppedParse`).

## Testes
- Os três YAMLs da corrida (`tests/PitWall.Connectors.IRacing.Tests/Data/oulton-session{0,1,2}.yaml`) saíram do
  `tools/qa/anonymize-session-yaml.ps1`. O roteiro troca todos os nomes, também os da IA (por cautela: alguns
  nomes de IA da corrida lembram pessoas reais), e todos os UserID, DriverUserID e TeamID, de forma consistente entre os três arquivos, além dos
  desenhos de carro, capacete e macacão. O piloto humano virou "Jogador D'Teste", da equipe "Equipe: Teste #1", com
  apóstrofo, `:` e `#`, para cobrir as aspas. No fim o roteiro procura cada nome, cada parte de nome e cada ID
  original nas cópias; se sobrar algum, apaga as cópias e falha. Conferido também à mão: nem o nome nem o ID reais
  aparecem nos arquivos.
- `SessionInfoYamlFilterTests` (30 casos):
  - o `SessionInfo` do recorte é igual ao do YAML inteiro pelo caminho antigo, campo a campo (JSON, também as listas),
    nos 3 arquivos × 3 sessões e nas amostras `Multiclass` e `Grid(32)`;
  - o recorte não muda quando só mudam resultados, câmeras, acerto, rádio, temperaturas e contadores;
  - o recorte muda com um piloto (nome, equipe, iRating, licença, número, pace car), um piloto que entra, a sessão
    (voltas, tipo, SubSessionID, corrida de equipe, limite de incidentes), o resultado da quali, um setor ou o tempo
    estimado;
  - CRLF dá o mesmo recorte;
  - o item de lista que começa por uma chave desconhecida continua um item à parte.
- `SessionInfoCacheTests` (8):
  - o reenvio igual mantém a mesma instância, a versão e o YAML guardado;
  - a mudança é lida em segundo plano, e o mais novo vence, com um agendamento só;
  - a troca de sessão é remontada do documento já lido;
  - o `Reset` descarta o pedido pendente;
  - um YAML inválido mantém a última sessão boa;
  - o parse pelo pool de threads de verdade chega;
  - os dois testes de alocação da tabela acima.
- A `FakeSdkMemory` reescreve o YAML no lugar quando cabe; antes, cada `ReplaceSessionInfo` recriava a memória
  inteira.
- Os testes do cache falhariam no código de antes: cada `SessionInfoUpdate` novo dava uma instância nova.

## Revisão (2026-11-15)
- **O `.sessionN.yaml` da sessão nova não era gravado** (bloqueava). Com a mesma `Version` na troca treino → quali →
  corrida, o `TelemetryService` só gravava o YAML da primeira sessão da gravação. Agora a decisão é do
  `SessionYamlFiles` (`src/PitWall.App/Services`), que grava a cada `SessionInfo` novo, por referência, e zera numa
  gravação nova. Testes: `SessionYamlFilesTests` (uma gravação que começa no treino grava os três arquivos; uma
  gravação nova grava a sessão atual de novo), `SessionInfoCacheTests.Practice_qualify_and_race_are_three_instances_even_with_the_same_crop`
  (os três YAMLs de Oulton Park dão três instâncias, com a mesma `Version` da quali para a corrida) e
  `SessionInfoYamlFilterTests.Qualify_and_race_yamls_give_the_same_crop`, que mostra o porquê.
- **Parse em andamento no `Reset`**: o cache aceita um parse de teste, e dois testes o seguram num
  `ManualResetEventSlim`. No primeiro, o parse do jogo antigo já saiu da fila quando o jogo reabre, e o resultado dele
  é descartado. No segundo, uma mudança que chega depois do `Reset`, com o parse antigo ainda rodando, é lida pela
  mesma thread de fundo assim que ele termina.
- **Árvore de chaves**: um tipo que o recorte não entende no `SessionInfoDocument` (número, array, dicionário, lista
  de textos) lança `NotSupportedException` ao montar a árvore, com teste.
- **Linha sem "chave:" na coluna 0**: sai do recorte com tudo que está abaixo dela, com teste.
- **Roteiro de anonimização**:
  - a equipe original do jogador entra na conferência final;
  - a mensagem de erro junta as sobras certo;
  - os IDs da corrida também são trocados: SubSessionID, SessionID, SeasonID, SeriesID, LeagueID e LeagueSeasonID.
    Aqui eram todos 0 (corrida offline), e rodar o roteiro de novo deu os mesmos três arquivos.
- O comentário do `IRacingConnector.SessionInfoYaml` diz que o YAML é o que deu a sessão atual.
- Testes agora: `SessionInfoYamlFilterTests` com 38 casos e `SessionInfoCacheTests` com 11.

## Para medir sem o jogo
O `SdkSimulator --yaml-every S` faz o YAML trazer o que o jogo manda e o app não lê: resultados da sessão, 40 grupos
de câmera, rádio, acerto e 27 campos a mais por piloto. A cada S segundos de relógio, ele reenvia o YAML só com esses
valores mudando. Com 32 carros são 68 KB; com 60, 112 KB. O bloco do YAML na memória passou de 128 para 256 KB, com
erro claro se não couber. O `tools/qa/perf.ps1` repassa a opção com `-YamlEvery 5`; sem o parâmetro, nada muda. A
medição na tela fica para depois do "pode rodar":
`powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\perf.ps1 -Profile all -Drivers 32 -Seconds 600 -YamlEvery 5`
(Release). Para o "antes", rode o mesmo comando com o app da `main` e o simulador desta branch.

## Pendências
- **Medir no jogo** (ou no simulador com `--yaml-every 5 --drivers 32`) com o "pode rodar". Esperado: a memória volta
  para perto dos 67–77 MB do simulador, sem os picos de heap a cada 5 s.
- **O `.sessionN.yaml` guardado ao lado de uma gravação** continua um por sessão (treino, quali e corrida), mas
  passa a ser o YAML que deu o último `SessionInfo` da sessão, não o do último reenvio. Os `ResultsPositions` finais
  da sessão deixam de ir para esse arquivo. O `.pwrec` tem os quadros. Se o arquivo final fizer falta para investigar,
  o gravador pode pedir o YAML cru no fim da sessão (fica fora do conector, no `TelemetryService`).
- **Roadmap, sem caixa nova** (decisão do Orquestrador): a L.8 continua marcada, porque a meta no simulador vale, e
  ganha a medição no jogo em Oulton Park com a causa e esta branch; a L.1, aberta, ganha "medir a memória no jogo
  depois da correção do SessionInfo".
- Fora do escopo: o `SessionInfoParserTests.Test_session_placeholder_irating_is_no_rating`, que já existia, tem o
  nome do Guilherme no YAML de exemplo.
