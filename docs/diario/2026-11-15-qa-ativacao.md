# Roteiro de ativação e apoiador refeito em `tools/qa` (L.6, parte 1 de 3) (2026-11-15)

Branch `etapa/qa-ativacao`. A L.6 continua aberta: esta é a parte 1 de 3 (ativação), escrita e conferida sem abrir
nada; falta rodar na tela, com o "pode rodar" do Guilherme.

- **O roteiro:** `tools/qa/activation.ps1`, um app por caso, cada caso numa pasta de dados temporária nova, apagada no
  fim. Casos (`-Case`, padrão `all`): `file` (abre como apoiador com um `license.pwlic` do `LicenseTool issue`, sem
  vínculo; o Sobre com o mural do servidor falso; "Desativar neste PC" sem chamar o servidor), `file-pick` ("Arquivo
  de licença" pela caixa Abrir do Windows, com a porta 1: adulterado, de outro PC e o certo), `key` (ativar, "PCs
  ativados · 2 de 3", "Liberar" o outro PC, "Desativar neste PC" e "Perdeu a chave?", com um e-mail inválido antes),
  `limit` (`--machines 3`: o 409 com a lista, liberar um com a chave digitada e ativar), `invalid` (licença adulterada
  em 1 byte abre na versão gratuita; chave com o verificador errado mostra o aviso e não habilita o Ativar),
  `offline` (porta 1: "Sem conexão" no Ativar e no "Perdeu a chave?") e `offline-bound` (licença presa a este PC com a
  porta 1: abre como apoiador e o "Desativar" avisa e mantém a licença). Segue o roteiro do `CLAUDE.md` › Licença no
  que o app faz: ativar → lista de PCs → liberar → desativar → "Perdeu a chave?". O e-mail de escolha e o "Sua chave"
  são do servidor.
- **Travas embutidas:** aborta com o `iRacingSim64DX11`, o `PitWallHUD`, o `SdkSimulator` ou o `FakeSupportServer`
  abertos e com a porta 54329 ocupada; recusa a pasta de dados real (pelas Documentos do Windows e pelos dois
  caminhos escritos) no `-Root`, no `-S`, no `-KeyFile` e num `PITWALL_DATA_DIR` do terminal; só o build Debug;
  `PITWALL_SDK_SUFFIX=-sim`; `PITWALL_API_URL` só `http://127.0.0.1:54329/` ou `http://127.0.0.1:1/`, posto no
  ambiente do processo do app (`ProcessStartInfo`) e conferido ali antes de cada botão que fala com o servidor
  (Ativar, Liberar, Desativar, Enviar), junto com o servidor falso vivo e respondendo o mural dele (ou a porta 1
  fechada); um `PITWALL_API_URL` de outro valor no terminal aborta; atualizações na porta 1 e desligadas. O servidor
  falso é aberto e fechado pelo próprio roteiro. A chave de desenvolvimento só tem o caminho passado ao `LicenseTool`
  e ao servidor falso: o roteiro só confere que o arquivo existe.
- **Como mexe na tela:** UI Automation com Invoke, Select e Value, sem mouse nem teclado; os textos procurados vêm do
  `Strings.resx` (o app abre em Português), então o roteiro acompanha mudança de texto. A janela fica por cima das
  outras para as fotos; com rolagem, uma foto em cima e outra embaixo.
- **O que fica registrado:** PASSOU/FALHOU por passo e o RESULTADO no fim; em `-S`, as fotos (`ativacao-<caso>-*`),
  o que o servidor falso escreveu e as linhas de licença do log do app.
- **Limites do servidor falso (sem mudar, como pedido):** ele só escreve uma linha por `/activate` e `/release` que
  deram certo. O `/claim`, o `/wall` e as respostas de erro (o 409 do limite) não aparecem no registro dele; o
  roteiro confere esses pela tela (a mensagem de "enviado" só aparece com 200). Ele aceita qualquer chave com o
  verificador certo, então o `404 invalid_key` de uma chave bem formada que não existe e o `403 revoked` não dão para
  testar com ele. Proposta ao Orquestrador: registrar todo pedido (endereço, status, chave mascarada) e uma opção de
  chaves desconhecidas ou revogadas, sem mudar o contrato do `docs/13`.
- **Para olhar na tela:** no limite de PCs, sem este PC na lista, os rótulos saem "PC 2", "PC 3" e "PC 4"
  (`ActivationPageViewModel`, `++others + 1`), numa lista de 3. Fica para o Guilherme dizer se é o esperado.
- **Depois da revisão:** no `limit`, liberar um PC sem licença neste PC esconde a lista até ativar de novo (o
  `Release` zera o `_atMachineLimit` e o `Refresh` some com ela); o passo agora confere a lista escondida, e o
  `/release` com 2 PCs continua conferido no servidor. A trava do iRacing se repete antes de cada app; a conferência
  da API ficou só na lista dos dois endereços; e o `/activate` do `key` confere no registro do servidor os 8
  primeiros caracteres do hash deste PC.
- **Primeira rodada na tela: "RESULTADO: OK · 0 passos", sem nenhum caso rodado.** O PowerShell não diferencia
  maiúsculas nos nomes de variável, e o `$script:case` interno sobrescrevia o parâmetro `-Case`: o `$todo` virava
  `@("")` e o `switch` não casava com nada. A variável virou `$script:caseName`, o parâmetro `$root` das buscas virou
  `$scope`, o `switch` ganhou um `default` que registra FALHOU, e o resumo diz FALHOU quando nenhum passo roda.
  Conferido sem abrir nada, por um verificador do AST: na versão antiga ele acha as colisões e monta o `$todo` vazio;
  na nova, nenhuma colisão, e o `$todo` sai com os 7 casos (`all`), `key` e `offline-bound`.
- **Segunda rodada na tela: 100 de 109 passos.** Os 6 casos fora o `file-pick` passaram inteiros. No `file-pick`, a
  caixa Abrir abriu, mas o campo "Nome" ficou vazio e os três arquivos falharam. A caixa abriu nas Documentos do
  usuário, e a foto da janela, tirada com ela aberta, mostrou as pastas pessoais. O `PickFile` foi refeito:
  - acha o campo pelo `Edit` 1148, pelo `Edit` dentro do `ComboBox` 1148 ou pelo rótulo "Nome";
  - escreve pelo `ValuePattern`, por `WM_SETTEXT` no HWND do `Edit` ou pelo teclado com o foco no campo, e confere
    o que ficou escrito;
  - confirma pelo botão Abrir, por `WM_COMMAND IDOK` ou por Enter;
  - primeiro leva a caixa para a pasta temporária do caso e confere que a lista mostra o arquivo de teste; depois
    escreve o caminho completo do arquivo;
  - registra no console o caminho que funcionou e, quando falha, os campos que a caixa tem; fecha a caixa com
    `WM_CLOSE` se não der.

  A foto da janela é pulada com a caixa aberta. A foto da caixa, uma por caso, só sai depois que ela está na pasta
  de teste, recortada na lista de arquivos e no rodapé, sem o painel das pastas fixadas nem a barra de endereço. O
  Windows guarda a última pasta da caixa por programa: o `PitWallHUD.exe` de verdade pode abrir a caixa numa pasta
  temporária já apagada, e aí o Windows volta para a pasta padrão. Não rodado depois da mudança.
- **Terceira rodada (`-Case file-pick`): "a caixa Abrir não apareceu" três vezes, com a caixa aberta na foto.** O UI
  Automation não achou a caixa entre as janelas da raiz com o pid do app. No WPF, a caixa tem a janela principal como
  dona e pode aparecer como filha dela. Sem detectar a caixa, a trava das fotos também falhou, e as fotos 02 a 04
  mostraram as pastas pessoais; o Orquestrador já as apagou. Agora a caixa é achada pelo Win32 (`EnumWindows`, pid do
  app, classe `#32770`, visível) e, sem ele, pelo UI Automation, na raiz e dentro da janela do app; o console diz o
  caminho que achou. A trava das fotos usa a mesma detecção, vale para qualquer `#32770` visível do app e não
  fotografa quando não dá para saber. Sem a caixa em 10 s depois do clique, o caso para: fecha toda `#32770` do app
  com `WM_CLOSE`, lista as janelas visíveis do app (classe e título) e registra FALHOU, sem foto. O C# novo compilado
  sozinho no PowerShell 5.1; o roteiro não foi rodado. Se falhar de novo, o passo vira manual.
- **Quarta rodada (`-Case file-pick`) e a decisão.** A caixa foi achada pelo Win32, mas o `ValuePattern.SetValue` no
  campo "Nome" estourou o tempo (HRESULT 0x80131505). Logo depois o caso parou em "Não é possível converter nulo para
  o tipo System.IntPtr": o caminho do `WM_SETTEXT` converteu um HWND nulo. A trava das fotos funcionou. Decisão: a
  ativação por arquivo vira passo manual. Ela está no `tools/qa/README.md` › Passos manuais e no checklist do
  `docs/10`, com os testes do `PitWall.Licensing` que já cobrem a validação. O `file-pick` saiu do `all` e ficou só
  com `-Case file-pick`, marcado como experimental. A detecção Win32 e a trava das fotos ficam. Um `Hwnd` sem valor
  agora vira `IntPtr.Zero` e pula o `WM_SETTEXT`, o `IDOK`, o `WM_CLOSE` e a foto da caixa, em vez de parar o caso.
- **Rodada final (`all`, 6 casos, no `b8ced1e`):** "RESULTADO: OK · 95 passos", 95/95, sem nenhuma foto pulada. A
  parte 1 da L.6 está rodada na tela; a ativação por arquivo fica como passo manual. A L.6 continua aberta pelas
  partes 2 e 3.
- **Também:** o `run-all.ps1` ganhou o `activation`; o `tools/qa/README.md`, a linha na tabela e a ativação e o apoiador
  riscados em "Roteiros perdidos"; o `docs/10` cita o roteiro no checklist e na seção dos roteiros.
- **Conferido:** sintaxe pelo parser do PowerShell (`ParseFile`, sem executar) e nenhum comando sem definição;
  `ensure-bom.ps1` (UTF-8 com BOM, CRLF na cópia de trabalho); `dotnet build` sem avisos; `dotnet test` verde (1.159,
  com o `PowerShellEncodingTests`). O roteiro não foi rodado: ele abre o app.
