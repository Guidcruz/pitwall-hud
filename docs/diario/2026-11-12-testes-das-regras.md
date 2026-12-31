# Testes que cobram as regras não negociáveis (2026-11-12)

Etapa `etapa/testes-das-regras`, vinda da auditoria geral de 2026-11-02. Sem caixa no roadmap; ligada na linha
"Depois da auditoria de 2026-11-02". Nenhum teste novo
achou violação no código de hoje; nada visível no app mudou.

- **Grafo e versão do .NET (regras 1, 2 e 4):** `RepositoryRulesTests.Project_graph_and_dotnet_versions_are_the_agreed_ones`
  lê cada `src/*.csproj` do disco e compara o `TargetFramework` e a lista exata de `ProjectReference` com o estado de
  hoje (Core, Settings, Licensing, Online e Recording em `net10.0`; App, conector, Overlays e UI em `net10.0-windows`).
  A falha lista tudo o que mudou, uma linha cada, e lembra que referência nova é decisão do Guilherme e entra antes no
  `docs/01`. Um projeto novo em `src/` também quebra. `Shared_build_files_do_not_change_the_dotnet_version` impede que
  um `Directory.Build.*` troque a versão por cima dos `.csproj`.
- **Regra 2:** `Only_the_app_knows_the_iRacing_connector` passa a enumerar os projetos do disco (todos fora o App e o
  próprio conector) e confere também as referências de tabela.
- **Regra 7:** `Has_no_GPL` procura "General Public License" (com ou sem "GNU", "Lesser", "Library" ou "Affero"
  antes, "License" ou "Licence"), "GNU LESSER", "GNU LIBRARY", "GNU AFFERO" e a sigla
  como palavra (GPL, GPLv3, LGPL-2.1, AGPL-3.0), sem pegar SIGPLAN ou GPLOT; o próprio detector tem casos dos dois lados.
  `Every_component_has_an_allowed_license_with_its_text` lê a tabela do começo do `THIRD-PARTY-NOTICES.txt` e aceita só
  MIT, Apache-2.0, BSD, OFL-1.1, domínio público e o crédito dos desenhos das pistas, com o texto completo de cada
  licença no arquivo.
- **O `return` silencioso do teste de pacotes:** o `Lists_every_package_in_the_app_build` saiu do
  `PitWall.Overlays.Tests` e foi para o `PitWall.App.Tests` (`AppBuildNoticesTests`). O motivo: esse projeto referencia
  o App, então o build compila o app antes e o SDK copia o `PitWallHUD.deps.json` para a pasta dos testes. O teste lê
  essa cópia, sem adivinhar Debug/Release nem a pasta do app, e falha com "compile antes: dotnet build PitWallHUD.sln"
  se ela faltar. Só deixar o teste falhar no Overlays.Tests quebraria um `dotnet test` isolado daquele projeto com o
  app ainda não compilado.
- **Regra 5:** `Xaml_has_no_fixed_texts` lê o XAML como XML e olha os atributos de texto de antes, mais `Run Text`,
  `AutomationProperties.Name` e `HelpText`, `ToolTipService.ToolTip`, o `Value` de um `Setter` dessas propriedades
  (também na forma qualificada, como `TextBlock.Text`) e o texto solto entre tags (fora de `Color`, `Geometry`,
  `FontFamily` e medidas, que são dados). Os atributos de tempo de design (`d:Text`) ficam de fora. Bindings e extensões
  continuam livres; o escape `{}` conta como texto. Casos do detector nos dois sentidos.
  Limite conhecido: um texto escrito dentro de um binding (`StringFormat`, `FallbackValue`, `TargetNullValue`) não é
  visto.
- **Pastas de build:** os testes que leem `src/` excluem `bin` e `obj` olhando só o caminho a partir de `src`, para um
  clone guardado dentro de uma pasta "bin" não excluir tudo.
- **Testes que dependiam do ambiente:** com `PITWALL_DATA_DIR` definido caíam `Default_root_is_PitWallHUD_in_documents`
  e `Downloaded_installers_stay_out_of_documents` (este a auditoria não tinha listado); com `PITWALL_API_URL`, o
  `Api_is_the_support_server_with_a_trailing_slash`. Agora `AppPaths.For(string?)` e `AppLinks.ApiFor`/`UpdatesFor`
  recebem o valor da variável; o `Default`, o `Api` e o `Updates` chamam essas funções com a variável, sem mudar o
  comportamento. Os testes usam null, vazio e um valor, e um teste confere que o estático lê a variável.
- **Verificação:** `dotnet build` com 0 avisos; `dotnet test` verde sem as variáveis e com as três no mesmo comando
  (pasta temporária nova fora do OneDrive, apagada no fim; porta 1; `-sim`). Na `main`, a segunda rodada dava 3 falhas.
  Cada teste novo foi visto falhar com uma mudança temporária (Overlays → Licensing, UI → Overlays, Recording →
  conector, Core em `-windows`, YamlDotNet como GPL-3.0-only, `Run` e `AutomationProperties.Name` fixos), desfeita em
  seguida.
- **`docs/10`:** nova seção "Regras não negociáveis cobertas por teste", com o teste de cada regra.
