# Roteiros restantes refeitos em `tools/qa` (L.6, parte 3 de 3) (2026-11-15)

Branch `etapa/qa-restantes`, criada da `main` em `b43b61f`. A L.6 continua aberta: esta parte foi escrita e
conferida a seco, sem abrir o app, o simulador nem janela; falta rodar na tela, com o "pode rodar". Com ela, todos os
roteiros perdidos de 2026-10-10 estão refeitos (`tools/qa/README.md` › Roteiros perdidos).

- **`tools/qa/special-cases.ps1`** (casos especiais e combustível, com o `SdkSimulator` na memória `-sim`), no estilo
  das partes 1 e 2 (um app por caso, pasta temporária nova, PASSOU/FALHOU por passo, `PreAbort`, FALHOU com 0 passos,
  detecção Win32 das caixas `#32770`, `Hwnd`). Só usa as opções que o simulador já tem; o simulador não mudou.
  - `caution` (`--caution 560-1060`, 10×): a "Média" do Combustível é 2,84 antes da amarela, a "Última volta" sob
    amarela é 1,70 e a média continua 2,84, sem "estimado", depois de duas voltas verdes. A média é achada pelo
    rótulo "Média" e pelo valor logo abaixo dele na grade (UI Automation, posição na tela), e não por qualquer "2,84"
    do overlay: a "Última volta" e o "Esticar o stint" também têm números assim. Limite: o filtro de voltas atípicas
    (±25 % da mediana) também tiraria as voltas de 1,70, então o caso confere a média certa, não qual dos dois filtros
    tirou a volta; a regra da amarela tem teste de unidade no `PlayerLapTracker`.
  - `team` (`--team`, coluna Piloto em "Os dois" no perfil): "PitWall Racing · … Almeida" no Standings e, depois da
    troca de piloto da volta 3 (linha "troca de piloto" na saída do simulador), "… Teixeira" no Standings e no
    Relative; o Combustível continua à vista.
  - `pause` (`--pause 520:25`): "Aguardando o jogo…", os overlays somem (janela escondida, pelo Win32), o log "Sem
    dados há … s; procurando o jogo de novo", o simulador volta, o app conecta, os overlays voltam, "Memória do SDK
    aberta" duas vezes e a média continua 2,84 sem "estimado" (o histórico da sessão fica guardado, `docs/11`).
  - `reconnect`: o simulador 1 termina sozinho (a memória passa a "desconectado"), o app mostra "Aguardando o jogo…" e
    esconde os overlays; o simulador 2 só abre depois do "procurando o jogo de novo", porque o app segura a memória
    `-sim` por 10 s e o simulador novo cria a memória com `CreateNew`.
  - `fuel-low` (12 L, 5×): a faixa "ENTRE NO BOX NESTA VOLTA · … voltas no tanque".
  - `fuel-planner` (apoiador, `license.pwlic` do `LicenseTool`, a chave só pelo caminho): a corrida inteira a 20× até a
    bandeirada (2700 s de sessão) grava "Consumo salvo: Ferrari 296 GT3 … 2,84 L/v" e `data\fuel-history.json`; um
    simulador novo em tempo real mostra o PLANEJADOR com "1 corrida" e "Largar com" na volta de apresentação (os 30 s
    iniciais), e ele some depois da largada. `fuel-planner-free`: o mesmo caminho na versão gratuita, sem consumo
    salvo e sem planejador.
  - O tempo de sessão vem da saída do simulador ("t=…s", a cada 5 s de relógio), redirecionada para um arquivo por um
    `Process` do C# do próprio roteiro (`Q67Proc`), que põe `PITWALL_SDK_SUFFIX=-sim` só no ambiente do simulador e
    confere o valor depois de abrir.
- **`tools/qa/app-screens.ps1`** (telas do app, sem o simulador):
  - `intro`: pasta vazia; escolhe Português, nome "Piloto Teste", o cartão do jogo, troca o Essencial (marcado de
    início) pelo Mínimo, confere "Iniciar com o Windows" desligado sem tocar nele, e o "Pronto" com "Bora pra pista,
    Piloto!", o pacote e "Tamanho dos overlays: 115 %" (ou 100 %, pela altura lógica do monitor principal; `docs/05`
    §5.23). Depois, a janela principal, o `settings.json`, o perfil com só Relative e Radar e a escala, o log "Perfil
    novo: overlays a …%" e a chave Run do Windows igual à de antes (ligar "Iniciar com o Windows" na introdução grava
    no registro, com o caminho do build de teste).
  - `pages-pt`, `pages-en`, `pages-es`: o idioma vai no `settings.json` de teste; as 6 páginas do menu e as telas de
    configuração de cada overlay ("Configurar →" e "← Overlays"), com foto. "iRacing" na tela só na Ajuda (com o filtro
    das perguntas do jogo, que esconde o grupo Geral) e no aviso de marcas do Sobre (`About.Brands.2`). Log sem
    `[ERR]` nem `[FTL]`.
  - `feedback-offline`: API na porta 1. Enviar desabilitado sem título ou sem texto; o aviso do que vai junto;
    Enviar sem e com o diagnóstico dá "Não deu para enviar" e "Feedback: Failed" no log, duas vezes, e nenhum "Sent";
    o "Copiar texto" aparece e não é clicado (mexeria na área de transferência). `Assert-AppEnv` antes de cada Enviar:
    pasta temporária, API e atualizações na porta 1, `-sim` e a porta 1 fechada.
  - `edit-background` (o único com mouse; avisa no começo): entra no modo edição pelo botão da janela principal e
    minimiza a janela; um clique no meio do overlay Sessão o seleciona (a etiqueta "x … · y …" aparece) sem mover; um
    clique no fundo, num ponto do próprio fundo (Win32 `WindowFromPoint` + `GA_ROOT`), a 60 px de qualquer janela do
    app e 200 px abaixo do topo (a faixa), tira a seleção, mantém o modo edição e deixa os overlays ligados por cima
    do fundo; sai pelo "Concluir" da faixa (UI Automation). O clique confere o cursor antes e durante; se ele sair do
    ponto, o clique não conta e o roteiro não clica mais na rodada (a ideia da trava do arrasto da parte 2).
  - Só aperta uma lista fechada de botões (`PressKey`/`PressEl`): nada de "Gerar relatório", "Copiar texto",
    "Comunidade", Ko-fi, links, pastas ou "Verificar atualizações".
- **`tools/qa/dry-check.ps1`** (novo): o verificador seco das partes 1 e 2 vivia no scratchpad; agora fica na pasta.
  Erros do parser, variáveis com o nome de um parâmetro (sem diferenciar maiúsculas), funções repetidas, comandos sem
  definição, variáveis lidas e nunca atribuídas, o C# dos `Add-Type` compilado num PowerShell novo (por um `.ps1`
  temporário com `-File`, com o caminho do código como parâmetro) e o BOM. Uma primeira versão passava o código com
  `-EncodedCommand`; o Orquestrador avisou que o hook barra isso (esconde o que roda), e virou o `.ps1` com `-File`.
- **Conferido a seco:** `dry-check.ps1` nos dois roteiros novos, nele mesmo, no `activation.ps1` e no
  `backup-profiles-updates.ps1`: `RESULTADO: OK`, o C# dos quatro compila. Num arquivo com erros de propósito (`$s`
  com o `-S`, `$case`, um comando inexistente, uma variável com erro de digitação e um C# que não compila), achou os
  6. As funções puras (no scratchpad, com `-File`): os `settings.json` e perfis dos dois roteiros abrem como JSON
  ("Padrão" com o acento certo, idioma, `updates.auto` falso, `teamName: Both`), os padrões dos textos (`Edit.Coords`,
  `Game.Connected`, `Fuel.BoxNowLaps`) casam com o texto formatado e não casam com outro, o "Feedback: Failed" com e
  sem aspas, o "t=…s" do simulador e o "Consumo salvo … 2,84 L/v" com ponto ou vírgula. `ensure-bom.ps1`;
  `dotnet build` sem avisos; `dotnet test` verde.
- **Achados** (os dois primeiros resolvidos depois, com decisão do Guilherme):
  - O `tools/FakeSupportServer` não aceita `POST /feedback` nem `/feedback/upload-url`: o envio de feedback com
    servidor (o que chega, sem dado pessoal além do que a pessoa escreveu) não foi escrito. Proposta: os dois
    endpoints no servidor falso, gravando o JSON recebido num arquivo da pasta de trabalho, e um caso `feedback-server`
    no `app-screens.ps1` que confere os campos contra o `docs/12` §4.7. **O Guilherme aprovou (2026-11-15)**, com a
    condição de parar se o app divergir do `docs/13`. **Parado antes de escrever:** o `FeedbackRequest`
    (`src/PitWall.Online/FeedbackClient.cs`) tem a propriedade calculada pública `IsValid`, e o `System.Text.Json`
    serializa propriedades só de leitura por padrão (o `FeedbackClient` não usa `[JsonIgnore]` nem
    `IgnoreReadOnlyProperties`): o `POST /feedback` sai com `"is_valid": true`, um campo que não está na tabela
    `feedback` do `docs/12` nem nos campos combinados no `docs/13` §12. Um servidor que grave o JSON direto na tabela
    recusaria a coluna desconhecida, e o app mostraria "não deu para enviar" a todo feedback. O
    `FeedbackClientTests.Sends_the_feedback_row_in_snake_case` confere os campos que vão, não os que não deviam ir.
    Também não dá para conferir aqui o pedido e a resposta do `/feedback/upload-url` (`{machine_hash, size}` →
    `{url, path}`): o `docs/13` §12 manda para o `docs/05` §4.7 do site, que não tem cópia neste repositório.
  - **Feedback resolvido (opção (a) do Guilherme, 2026-11-15).** Contexto dele: o `IsValid` existe desde 2026-10-09 e
    em 10/10 um feedback de teste chegou à produção, então a função de verdade aceita o campo; não quebrava, mas saía
    do contrato (regras 2 e 3). Decisão no `docs/decisoes.md`; o `docs/13` não mudou.
    - **App** (`6eda798`): `[JsonIgnore]` no `FeedbackRequest.IsValid`. Testes novos no `FeedbackClientTests`:
      `Feedback_body_has_exactly_the_table_columns` (com e-mail, overlay e diagnóstico, as 14 colunas da tabela que o
      app manda; sem eles, o que é nulo não vai) e `Upload_url_body_has_only_the_machine_hash_and_the_size`. O
      primeiro falhou antes da correção ("contains 1 item(s) too many": `is_valid`) e passou depois; o segundo já
      passava.
    - **Servidor falso** (`tools/FakeSupportServer/Program.cs`): `POST /feedback/upload-url` lê `size` (até 10 MB) e
      devolve `{url, path}`, com a `url` em `http://127.0.0.1:<porta>/feedback/upload/diagnostico-NNN.zip` e o `path`
      `diagnostics/diagnostico-NNN.zip`; `PUT /feedback/upload/{nome}` grava o `.zip`; `POST /feedback` confere título
      e texto (como o servidor de verdade) e responde `{}`. Cada pedido fica gravado como chegou em `feedback\` na pasta
      de trabalho (`NNN-feedback.json`, `NNN-upload-url.json` e o `.zip`), com uma linha no console. Só em 127.0.0.1,
      sem pacote novo; o servidor falso não tem projeto de testes. **O upload-url e o `PUT` seguem o que o
      `FeedbackClient` faz: conforme o app; conferir com o `simracing-tools-web`.**
    - **Roteiro:** caso `feedback-server` no `app-screens.ps1` (o 7º do `all`), com o servidor falso na 54329 (aberto e
      fechado pelo roteiro, sem a chave privada), apoiador com o `license.pwlic` do `LicenseTool`, o nome "Piloto
      Teste" e o perfil "Perfil do Piloto". Envia sem diagnóstico e sem e-mail, depois com os dois, com o
      `Assert-Safe` (o `Assert-AppEnv` mais o servidor falso vivo e respondendo o mural dele) antes de cada Enviar.
      Confere o que o servidor gravou: exatamente as colunas da tabela, título, texto e e-mail escritos, `kind`,
      `origin`, `app`, a versão do build, `pt-BR`, `is_supporter`, o `machine_hash` deste PC (o do feedback, não o da
      licença), o perfil "Perfil do <nome>", o `diagnostic_path` só no segundo; o `upload-url` só com `machine_hash` e
      `size` (igual ao tamanho do `.zip`); o `.zip` com info, configurações, perfis e logs, sem `license`, e nenhum
      valor fora do que a pessoa escreveu com a chave, uma chave PWHD, a licença, "Piloto" ou "Teste", o usuário do
      Windows ou a pasta do usuário. As funções de conferência foram testadas a seco (no scratchpad, com `-File`): o
      JSON no formato do app passa, o mesmo com `is_valid` falha, e o nome, a chave e a pasta são achados, inclusive
      a pasta escrita em JSON; o texto já redigido não acusa nada.
    - O passo manual "Feedback com servidor" saiu do README e do `docs/10`.
  - O `docs/03` §8 não dizia o que o clique no fundo do modo edição faz. O código (`OverlayManager.EnsureBackdrop`) tira
    a seleção e traz os overlays para a frente, sem sair do modo edição; o roteiro confere isso. **Decisão do
    Guilherme (2026-11-15): fica como está**; a linha entrou no `docs/03` §8 e no `docs/decisoes.md`.
  - A "parada sob SC custa ~X s" do `docs/11` (Bandeira amarela) não existe no app (nenhum texto no `.resx`).
  - O simulador não tem: sessão de treino (treino → corrida), parada do jogador no box (marca de reabastecimento) nem
    o jogador fora do carro numa corrida de equipe (Inputs e Radar escondidos). Ficaram como passos no jogo ou numa
    gravação (`tools/qa/README.md` › Passos manuais).
- **Também:** `run-all.ps1` com `special-cases` e `app-screens`; no `tools/qa/README.md`, as três linhas da tabela, os
  passos manuais (relatório de diagnóstico pela caixa Salvar e o que só o jogo dá) e todos os
  "Roteiros perdidos" riscados (o mapa estava no `map-shot.ps1`); o `docs/10` cita os roteiros no checklist (idioma,
  introdução, modo edição, casos especiais e combustível, diagnóstico, "iRacing" na tela, feedback) e no parágrafo
  dos roteiros; a L.6 no roadmap com a parte 3, ainda aberta.
- **Revisão do `264434a` (NÃO APROVADO por 1 BLOQUEIA e 5 NIT), corrigida num commit à parte:**
  - **BLOQUEIA, `SafeClick`:** o roteiro conferia o cursor e a janela no PowerShell e só depois chamava
    `mouse_event(LEFTDOWN)` sem coordenadas: o botão descia onde o cursor estivesse, e um movimento entre a conferência
    e o clique o mandava para outro ponto. Agora a conferência e o clique ficam no C# (`Q66Win.ClickAt`), sem o
    PowerShell no meio: cursor no ponto (±2 px), a janela de primeiro nível do ponto é a esperada e do app, logo em
    seguida um único `SendInput` com `MOVE | ABSOLUTE | VIRTUALDESK | LEFTDOWN` no ponto normalizado da tela virtual,
    70 ms, o cursor de novo e o `LEFTUP` absoluto no mesmo ponto (sempre). Cursor fora antes ou depois: o clique não
    conta e os seguintes não são feitos, como antes. O `mouse_event` saiu.
  - `dry-check.ps1`: os temporários são apagados num `finally`, e o PowerShell filho roda com 60 s de limite
    (`WaitForExit(60000)` e `Kill`), sem janela.
  - O comentário do `feedback-offline` dizia que o app monta o `.zip` na pasta temporária; o `BuildReport` monta na
    memória.
  - Os `pages-*` também comparam a chave Run do Windows antes e depois; o valor de antes é lido no `Run-Case`, antes
    de abrir o app (o `intro` usa o mesmo).
  - Os dois roteiros conferem o iRacing a cada volta do `WaitFor` (e do `WaitSim`): se o jogo abrir no meio, o caso
    para e o `Run-Case` fecha o app e o simulador. A espera entre casos usa `-NoGameCheck`, e o laço dos casos confere
    antes do próximo, sem perder o resumo.
  - As fotos do `edit-background` recortam só a área das janelas do app no monitor, com 40 px de folga (o véu do
    modo edição é transparente); o cabeçalho avisa que o que está atrás, perto dos overlays, aparece.
- **Rodada na tela (Orquestrador, com o "pode rodar", no `86d0ad1`):** `special-cases.ps1` deu `RESULTADO: OK`, 93/93
  passos, os 7 casos; `app-screens.ps1` deu 204/210. O `intro` e o `feedback-server` rodaram de novo, com a saída
  inteira, e os 6 FALHOU vieram de duas causas, as duas do roteiro (corrigidas num commit à parte):
  - **`feedback-server`, o `.zip` do diagnóstico não era lido** (1 FALHOU, e duas conferências que passaram sem olhar
    nada). O servidor recebeu o `.zip` inteiro (3332 bytes, igual ao `size` do `upload-url`; 4 arquivos, diretório
    central certo, conferido byte a byte no scratchpad), mas o `ZipFile` do .NET Framework, o do PowerShell 5.1, o
    abre sem erro e com **0 entradas**: ele não aceita `<` e `>` num nome de arquivo (ao criar, recusa com
    "Caracteres inválidos no caminho"; ao ler, devolve a lista vazia), e o diagnóstico do app traz
    `profiles/Perfil do <nome>.json`, o marcador do filtro de dados pessoais no nome do arquivo do perfil. Com a
    lista vazia, "sem license.pwlic" e "sem a chave, a licença, o nome…" passavam sem ter olhado nada. Agora o roteiro
    lê o `.zip` com um leitor próprio no C# (`Q66Zip`: o diretório central e o `DeflateStream`, sem o `ZipArchive`),
    e as três conferências do diagnóstico dão FALHOU quando a lista vem vazia ou não pode ser lida, com o motivo.
    Testado a seco (scratchpad, `-File`) com as mesmas funções: o `.zip` real da rodada (os 4 arquivos, sem
    vazamento), um limpo (passa), um com `license.pwlic`, a chave e o nome (as duas de conteúdo falham e dizem o
    quê), um vazio e um arquivo que não é `.zip` (as três falham).
  - **`intro`, o pacote** (4 FALHOU, mais o resumo da escala): o cartão do pacote é um `RadioButton` sem `Content`,
    com o nome só no `ControlTemplate`, cujos textos não aparecem na visão de controles do UI Automation (a que o
    `FindAll` usa); o roteiro não achava "Mínimo", não escolhia, e o perfil ficou com o Essencial. Agora o cartão é
    achado pelo texto na visão crua (`RawViewWalker`) e, sem ele, pela ordem do enum `OverlayPack` (Mínimo, Essencial,
    Completo, da esquerda para a direita); o passo diz qual caminho achou. O resumo do "Pronto" aparece no UI Automation
    como o `ToString` do record (`SummaryRow { Key = …, Value = … }`), sem os `TextBlock`: o roteiro aceita os dois
    jeitos (o valor da escala já estava certo).
  - **Achado no app, sem mudar nada (proposta):** o nome `Perfil do <nome>.json` dentro do diagnóstico tem `<` e `>`,
    que o Windows não aceita em nome de arquivo. Quem extrair o `.zip` no Windows (o painel admin, ou o Guilherme no
    Explorer) pode ter erro nesse arquivo. Proposta: o `DiagnosticReport` trocar `<` e `>` por outro marcador só no
    nome do arquivo (ex.: `_nome_`), com teste; o conteúdo continua com `<nome>`.
- **Rodada final (Orquestrador, no `118e3a9`, com o "pode rodar"):** `app-screens.ps1 -Case intro` deu
  `RESULTADO: OK`, 25 passos, com o cartão do pacote achado pelo texto, na visão crua; `-Case feedback-server` deu
  `RESULTADO: OK`, 44 passos, com o diagnóstico lido (`info.txt`, `settings.json`, `profiles/Perfil do <nome>.json` e
  `logs/pitwall-20261115.log`) e nada vazado. Os outros casos das telas (`pages-pt`, `pages-en`, `pages-es`,
  `feedback-offline`, `edit-background`) tinham passado no `86d0ad1`, e o `special-cases.ps1` deu 93/93. **A L.6
  está fechada:** as três partes refeitas e rodadas na tela em 2026-11-15; os passos manuais ficam no
  `tools/qa/README.md`. Para depois da 0.1.0, no roadmap, como propostas: o `<` e o `>` no nome de arquivo do
  diagnóstico; o teste do `PitWall.Core.Tests` que falhou uma vez (483/484) e não se repetiu; os nomes repetidos que o
  `dry-check.ps1` acusa no `map-shot.ps1` (`$Replay`) e no `startup-failure.ps1` (`$Data`); e os NITs do servidor
  falso (só os nomes de upload que ele emitiu, 10 MB no `PUT`, 400 para título que não é texto, a pasta `feedback\`).
- **Na tela, quando rodar:** um teste por vez, sem o iRacing; `special-cases.ps1` leva perto de 15 min (os dois
  `fuel-planner*` têm uma corrida inteira a 20× cada); `app-screens.ps1 -Case edit-background` mexe o cursor (não
  mexer no mouse).
