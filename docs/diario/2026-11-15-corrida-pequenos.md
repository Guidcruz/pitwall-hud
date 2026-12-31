# Pequenos da corrida de conferência: `race-launch.ps1` em Release, a ideia do vácuo e um nome real num teste (2026-11-15)

Ajuste `ajuste/corrida-pequenos`. Sem caixa fechada no roadmap; uma ideia nova entrou em "Depois da 0.1.0".

- **O `-Root` vazio no `race-launch.ps1`:** o padrão `$Root = (Split-Path -Parent (Split-Path -Parent
  $PSScriptRoot))` dentro do `param()` quebrava com "não é possível associar o argumento ao parâmetro 'Path' porque
  ele é uma cadeia de caracteres vazia". Reproduzido fora do repositório, no PowerShell 5.1.26100: o que dispara é o
  `[Parameter(Mandatory)]` do `-Data`, que torna o script avançado. Com `-File`, os padrões do `param()` de um script
  avançado rodam antes de o `$PSScriptRoot` existir. Chamado com `&` ou `.\` funciona, e um script sem
  `[Parameter(...)]` funciona também com `-File`. Agora o `-Root` padrão é vazio e o corpo calcula a raiz quando ele
  vem vazio. Conferido numa cópia só do cabeçalho: sem `-Root` sai a raiz certa, com `-Root` vale o passado.
- **Os outros roteiros:** só o `race-launch.ps1` junta o `$PSScriptRoot` no `param()` com um `[Parameter(...)]`. O
  `perf.ps1`, o `map-shot.ps1` e os demais com o mesmo padrão não são avançados e funcionam com `-File`; o
  `race-shots.ps1` e o `anonymize-session-yaml.ps1` são avançados, mas não usam o `$PSScriptRoot` no `param()`. O
  `exit-test.ps1` passa o `-Root` explicitamente ao chamar o `race-launch.ps1`. Nenhum outro mudou; a armadilha ficou
  anotada no `tools/qa/README.md`.
- **Release por padrão:** a medição da corrida agora é em Release, como o usuário roda e como o `perf.ps1` já mede.
  O `-Config` padrão do `race-launch.ps1` passou de `Debug` para `Release`. O Debug só serve para o apoiador com a
  licença de desenvolvimento, que nada na corrida de conferência exige (tudo que serve para correr é grátis), e fica
  em `-Config Debug`. O `exit-test.ps1` continua em Debug, porque passa o próprio `-Config`. Sem o `PitWallHUD.exe`
  do build escolhido, o roteiro avisa e sai sem abrir nada. Cabeçalho do roteiro e `tools/qa/README.md` (passos 1 e 3
  e a tabela) dizem que o Release é o caminho da medição.
- **Fica para o Orquestrador:** o `CLAUDE.md` ("Montagem: build Debug" na corrida de conferência) ainda diz Debug; o
  ajuste não mexe nele.
- **A ideia do vácuo:** em "Depois da 0.1.0", sem número, a distância do carro bem perto à frente (e atrás) no Mapa,
  como a borda do carro ao lado. Metros ou segundos, onde mostrar e a partir de que distância ficam para decidir.
- **Nome real num teste:** o `Test_session_placeholder_irating_is_no_rating` (`SessionInfoParserTests.cs`) trazia
  o nome completo do Guilherme no YAML de exemplo; virou "Jogador D Teste", o mesmo estilo do piloto humano dos YAMLs
  anonimizados. O teste continua conferindo que o IRating 1 com "R 0.01" da sessão de teste vira "sem iRating". O ID
  de piloto dele não aparecia em `tests/` nem em `src/`. Os outros "Guilherme" ficam: nome genérico de exemplo no
  `RedactorTests` e no `JsonStoreTests`, e menções às decisões dele em comentários e mensagens de teste.
- **Conferido:** `dotnet build` sem avisos, `dotnet test` verde (972, com o `PowerShellEncodingTests`), `dotnet
  format` no `.cs` tocado, `ensure-bom.ps1` sem nada a corrigir e o `race-launch.ps1` em CRLF com BOM e sem erro de
  sintaxe pelo parser do PowerShell. O roteiro não foi rodado: ele abre o app.
