# L.41: o ensaio da atualização no Windows Sandbox (2026-11-28)

## Estado final
- Origem: decisão 27 da [auditoria de 27/11](2026-11-27-auditoria.md); desenho aprovado pelo Guilherme em 28/11 ("recomendadas" e "pode comecar"), registrado em `docs/decisoes.md`.
- Entregue: `tools/qa/update-e2e.ps1` (`-Prepare`, `-Pack` e `-Cleanup` no PC; `-Inside` no Sandbox), o passo a passo em `tools/qa/README.md` › Ensaio da atualização, o item em `docs/10` e o teste `QaScriptsTests.Update_rehearsal_installs_only_inside_the_sandbox_without_network`.
- Nenhuma mudança de código do app: a main e o Release continuam só com a pública de produção.
- Rodou no PC (sem abrir nada): `-Prepare` numa pasta de `%TEMP%` (worktree descartável em `--detach`, chave de teste, 1 linha trocada, `installer-check` OK), as recusas (OneDrive, `-Pack` sem os artefatos, `-Inside` fora do Sandbox) e o `-Cleanup` (worktree removido sem `--force`, registro e pasta apagados).
- **Feita** em 28/11, no `08096da`, com o "pode rodar" do Guilherme e a rede do Sandbox desligada (o loopback funciona; o plano B não foi preciso). Parte update (22:31): RESULTADO: OK, 56 de 56. Parte auto (22:35): RESULTADO: OK, 20 de 20.
- Update: a atualização pelo Sobre da 0.0.90 até a 0.0.91 reaberta pelo `/RELAUNCH`, com as variáveis herdadas; os dados iguais; 322 arquivos; nada no cache; sem `[ERR]`. Os três negativos (0.0.92 ChecksumMismatch, 0.0.93 BadSignature, 0.0.94 Unsigned sem GET do `.exe`); o app continuou na 0.0.91.
- Auto: na pasta padrão do Sandbox, a 1ª procura, 1 min depois de abrir, achou a 0.0.91, baixou e conferiu sozinha e instalou ao fechar pelo X, sem `/RELAUNCH`.
- 1ª rodada (no `4cd62f3`): 42 passos passaram e o 43 parou num clique do roteiro num botão ainda apagado; corrigido na rodada 3. Rodada 2: as correções da revisão.
- Ficam para o bloco A do `/release` (L.7): o `publish.ps1` assinado com a chave de produção e o smoke no commit candidato. O ensaio entrou entre os blocos A e B (`3553844`). Para depois da 0.1.0: os arquivos do rascunho no Sandbox e o "Verificar" apagado com o mural fora do ar (proposta).
- Falta: rodar de novo o `-Cleanup` da pasta do ensaio (`%TEMP%\pw-ensaio-l41`). O 1º, no `e338097`, parou no registro do worktree que o git não apagou ("Permission denied"); o `-Cleanup` agora trata isso como aviso (abaixo).

## O desenho
- No PC, o `-Prepare` cria a pasta do ensaio (com a marca `.pw-ensaio-l41`), o worktree descartável em `repo\`, a chave de teste em `chaves\` pelo `LicenseTool installer-keygen` (a privada fica só no arquivo) e troca só a linha do `ProductionText` em `src/PitWall.Online/InstallerKeys.cs`, conferindo que o `git diff --numstat` é `1 1` nesse arquivo. Com a linha trocada, o `installer-check` e o `installer-verify` do `publish.ps1` passam com a chave de teste.
- O `-Pack` confere o SHA-256 e o `.sig` dos dois instaladores, gera os negativos (o instalador real da 0.0.91 servido como 0.0.92 com o `.sha256` da 0.0.90, 0.0.93 com o `.sig` de outra chave de teste, 0.0.94 sem `.sig`; versões diferentes porque o app não baixa de novo, na mesma sessão, uma versão recusada) e escreve os `.wsb` com a rede desligada.
- No Sandbox, o servidor de releases é o `TcpListener` do `backup-profiles-updates.ps1`, com o JSON trocável e o corpo em pedaços de 64 KB. O app reaberto pelo instalador não é aberto pelo roteiro: a linha "PitWall HUD 0.0.91 iniciando" no log de `C:\ensaio\dados\logs` e a pasta padrão vazia provam que ele herdou as variáveis.
- Os hashes dos dados ficam sem o `lastUsedUtc` dos perfis (o app grava a hora a cada abertura, `SettingsService.cs:32`); as cópias de antes e de depois vão para a saída, para comparar se diferirem.
- `QaScriptsTests`: o `update-e2e.ps1` entra com o `smoke-publish.ps1` na lista dos que abrem o app que o `publish.ps1` gera (não compilam antes); as quatro variáveis continuam cobradas.

## O que ficou de fora e os riscos que a rodada vai mostrar
- Se o loopback não funcionar com `<Networking>Disable</Networking>`, o primeiro passo diz; o plano B (`-Pack -Network`) só com decisão do Guilherme.
- O instalador ainda aberto quando o app 0.0.91 começa pode deixar o instalador baixado em `cache\updates` (o `Discard` não apaga um arquivo em uso); o passo "nada em cache\updates" vai dizer.
- O usuário do Sandbox (`WDAGUtilityAccount`) é a trava do `-Inside`; se uma versão do Windows mudar o nome, o roteiro recusa e diz o nome encontrado.

## Rodada 2 (revisão de 10f8d44..32086d6)
- **`ExitCode` do `Start-Process -PassThru`** (BLOQUEIA 1): o roteiro guarda o handle logo depois (`$null = $p.Handle`), mantendo a linha `Start-Process -FilePath $setup`. É o único `Start-Process -PassThru` do roteiro; o `Run-Tool` e o `Start-App` usam `Process.Start`, que já guarda o handle. Prova no PowerShell 5.1.26100.10068 do PC, com `cmd /c exit 0` e `WaitForExit(10000)`: antes e depois deram `ExitCode=0` (com `exit 3`, depois, 3). O defeito não se reproduziu aqui; a correção fica como defesa, porque o caso conhecido do 5.1 é o processo que sai antes de alguém abrir o handle, e o instalador do Inno Setup tem um processo filho.
- **`.Keys + .Keys`** (BLOQUEIA 2): virou `@($before.Keys) + @($after.Keys)`; não há outro `+` em `.Keys`/`.Values` no roteiro. Prova com dois `[ordered]`: antes, a soma funcionou (a,b,b,c); depois, a mesma conta deu as chaves que diferem (a,c). Também não se reproduziu aqui; a forma nova não depende de como o PowerShell soma uma coleção que não é array.
- **iRacing (regra 9):** a checagem dentro do Sandbox não enxerga o PC. O `-Pack` recusa com o `iRacingSim64DX11` aberto no PC; as duas checagens do `-Inside` dizem num comentário que só valem lá dentro; o passo 5 do `tools/qa/README.md` pede o iRacing fechado no PC.
- **`-Thumbprint ''`:** no `publish.ps1`, o `$Thumbprint` vazio deixa o `$signtool` nulo, e nem o `signtool` nem o `/S` do ISCC rodam (sem eles, nada de timestamp). Conferido num roteiro de prova: chamado de um PowerShell 5.1, o `powershell -File ... -Thumbprint ""` falha com "Falta um argumento para o parâmetro 'Thumbprint'" (o 5.1 some com o `""` passado a um `.exe`). Já o `powershell -Command "& '...' -Thumbprint ''"` chega vazio, mesmo com `PITWALL_SIGN_THUMBPRINT=ABC123` no ambiente. Por isso o `-Prepare` imprime os dois publish pelo `-Command`.
- **NITs:** o `VersionOf` lê o `ProductVersion`, e os rótulos dos passos e o `docs/10` agora dizem ProductVersion; o `PressUpdate` chama o `Guard` antes do `Invoke`; o `-Cleanup` também reconhece o `WindowsSandboxServer` (24H2+).
- **`dry-check.ps1` no `update-e2e.ps1`** (nas duas rodadas): 0 erros de sintaxe, 58 funções, o bloco C# (`E2EWin` e `E2EReleases`) compila, BOM sim, RESULTADO: OK. Ele lê o texto e compila o C#, mas não roda o roteiro: não pega erros de execução como os dois BLOQUEIA.
- **Rodou de novo no PC:** `-Prepare` em `%TEMP%\pw-ensaio-l41-prova2` (diff `1 1` no `InstallerKeys.cs`, os comandos novos), o `-Pack` sem os artefatos (recusa) e o `-Cleanup` (worktree e pasta apagados). `QaScriptsTests` e `OverlayPacksTests` verdes.
- **Para depois da 0.1.0** (decisão do Guilherme de 28/11, "recomendado"): conferir no Sandbox os arquivos do rascunho, com o app da última release pública se atualizando para o instalador do rascunho assinado com produção (`-OldInstaller`/`-NewInstaller`). Premissa conferida: o Release só confia na pública de produção (`InstallerKeys.cs:46-53`).

## 1ª rodada no Sandbox (28/11, no 4cd62f3) e a rodada 3
- **Passaram os passos 01 a 42:**
  - o servidor em 127.0.0.1 respondeu com a rede do Sandbox desligada (o plano B não foi preciso);
  - a 0.0.90 instalou com `/SILENT` (código 0);
  - Sobre › "versão 0.0.91 disponível" › "Baixar e instalar" › "pronta para instalar", com os GETs do `.sha256`, do `.sig` e do `.exe` (User-Agent `PitWallHUD/0.0.90`);
  - "Instalar agora": o app fechou e o instalador o abriu de novo pelo `/RELAUNCH=1`;
  - ProductVersion e DisplayVersion 0.0.91;
  - a linha "PitWall HUD 0.0.91 iniciando" em `C:\ensaio\dados\logs`: o app reaberto herdou as variáveis;
  - nada na pasta padrão;
  - os hashes dos dados iguais e os 322 arquivos instalados iguais;
  - `cache\updates` vazio e nenhum `[ERR]`;
  - o 1º negativo (0.0.92, `.sha256` trocado): "o download não deu certo; tente de novo", o log `Download da versão 0.0.92: "ChecksumMismatch"` e nada no cache.
- **Parou no 43** (o 2º negativo, outra chave), com `Exception calling "Invoke" with "0" argument(s): "Unrecognized error."`. O servidor não recebeu o GET /releases da 0.0.93, e na foto 42 o "Verificar atualizações" está apagado: o roteiro clicou no botão ainda desabilitado.
- **Causa** (conferida no código):
  - o `CheckUpdatesCommand` é um `[RelayCommand]` assíncrono (`src/PitWall.App/Pages/AboutPageViewModel.cs:123-128`) e fica apagado enquanto a tarefa roda;
  - a tarefa faz `CheckAsync` e depois `LoadWallAsync(force: true)` (`:127`, `:243-253`), que vai ao mural na API da porta morta (`WallClient.cs:65`), pelo `HttpClient` com prazo de 30 s (`App.xaml.cs:55`, passado em `App.xaml.cs:203`);
  - o status da atualização já aparece, e o "Baixar e instalar" (outro comando) roda; mas o "Verificar" só volta quando o mural responde ou estoura o prazo;
  - na rodada, o 2º "Verificar" veio poucos segundos depois do 1º (o 1º GET /releases às 22:06:49, o ChecksumMismatch às 22:06:50.645 e, depois, só os passos 41 e 42 e a foto), ainda dentro dessa espera.
- **Não é defeito do app que trave:** o botão volta sozinho, em no máximo uns 30 s.
- **Observação para o Guilherme:** com o mural fora do ar, o "Verificar" fica apagado até 30 s depois de o resultado já estar na tela; com internet, o mural responde rápido. Não mexi no app; se ele quiser, fica como etapa nova (por exemplo, o mural fora do comando do botão).
- **Rodada 3, no roteiro:**
  - todo clique passa pelo `InvokeButton`, que confere a lista negra, espera o botão habilitar (até 60 s, mais que os 30 s do app), escreve "esperou N s o botão '…' habilitar" quando passa de 1 s e transforma um botão que não habilita ou um Invoke que lança num FALHOU com o motivo;
  - o "Verificar atualizações" e o "Baixar e instalar"/"Instalar agora" usam esse clique;
  - o NIT `$public =(` virou `$public = (`;
  - `dry-check`: OK; `QaScriptsTests` e `OverlayPacksTests` verdes.
- **O "baixando" que o Guilherme viu.** Ele olhava a tela e disse "estava baixando quando abriu, está aberto". Isso não foi confirmado com ele, e o roteiro não mostra um download em curso naquela hora: o passo 39 já tinha lido "o download não deu certo", e o download da 0.0.92 durou menos de 1 s (do `Available` às 22:06:50.017 ao `ChecksumMismatch` às 22:06:50.645). Mesmo assim, o roteiro agora cobre esse caso:
  - antes de cada "Verificar atualizações", espera até 60 s o Sobre sair de "procurando…"/"baixando…" e escreve quanto esperou;
  - se o prazo estoura, o FALHOU diz em que estado o Sobre estava, lido dos textos `About.Update.*` do `.resx` (`AboutState`); o botão apagado e o clique recusado também dizem o estado.

## 2ª rodada no Sandbox (28/11, no 08096da)
- O Orquestrador rodou o `-Pack` de novo e o Guilherme abriu os dois `.wsb`, com o "pode rodar" dele (a parte auto com "recomendado, pode rodar"). A rede do Sandbox estava desligada nas duas partes.
- **Parte update** (`ensaio.wsb`, 22:31:58): RESULTADO: OK · 56 passos, todos PASSOU.
  - Passos 01 a 06: o servidor respondeu em 127.0.0.1; a 0.0.90 instalou com `/SILENT` (código 0), com ProductVersion e DisplayVersion 0.0.90, e o instalador não abriu o app.
  - Passos 07 a 11: o app abriu e fechou na `C:\ensaio\dados`, sem `.bad`; ficaram 3 arquivos com hash.
  - Passos 12 a 19: "versão 0.0.91 disponível" › "pronta para instalar", com os GETs do `.sha256`, do `.sig` e do `.exe` (User-Agent `PitWallHUD/0.0.90`).
  - Passos 20 a 35: "Instalar agora"; o app reaberto pelo `/RELAUNCH=1`; ProductVersion e DisplayVersion 0.0.91; o log da 0.0.91 em `C:\ensaio\dados\logs` (herdou as variáveis); nada na pasta padrão; o Sobre na 0.0.91; os dados iguais; todos os `PitWall*` na 0.0.91; os mesmos 322 arquivos; `cache\updates` vazio; sem `[ERR]`/`[FTL]`.
  - Passos 36 a 56: os três negativos, cada um sem nada no cache e sem instalador aberto:
    - 0.0.92: "o download não deu certo", ChecksumMismatch;
    - 0.0.93: "foi recusada", BadSignature;
    - 0.0.94: "foi recusada", Unsigned, sem GET do `.exe`.

    No fim, continua na 0.0.91 e sem `[ERR]`/`[FTL]`.
  - Nesta rodada, nenhum clique precisou esperar 1 s ou mais (não há linha "esperou" no resultado). A espera do `InvokeButton` e do `Check` ficou de reserva.
- **Parte auto** (`ensaio-automatico.wsb`, 22:35:58): RESULTADO: OK · 20 passos, todos PASSOU.
  - A 0.0.90 abriu na pasta padrão do usuário do Sandbox, sem `PITWALL_DATA_DIR`, e sem "Atualização automática desligada" no log.
  - Sozinho, o app deu `Available (0.0.91)` e "baixada e conferida".
  - Fechado pelo X, instalou (DisplayVersion e ProductVersion 0.0.91), sem abrir de novo.
  - A 0.0.91 abriu, sem nada em `%LOCALAPPDATA%\PitWallHUD\updates` e sem `[ERR]`/`[FTL]`.
- Os registros ficam em `%TEMP%\pw-ensaio-l41\saida\` até o `-Cleanup`: resultados, fotos, logs do app e do Inno Setup, pedidos ao servidor e `dados-antes`/`dados-depois`.
- **Proposta para depois da 0.1.0** (sem decisão tomada; linha no `docs/roadmap.md`): tirar o mural do comando do "Verificar atualizações". Hoje o botão fica apagado até 30 s com o mural fora do ar (`AboutPageViewModel.cs:123-128`, `App.xaml.cs:55`).

## O -Cleanup e o registro que o git não apaga (28/11)
- **O que aconteceu.** O Orquestrador rodou o `-Cleanup` na pasta do ensaio, no `e338097`, com o Sandbox fechado. O git apagou a pasta `repo\` do worktree descartável, mas não o registro: `git worktree remove` saiu com o código 255 e "failed to delete '…/.git/worktrees/repo': Permission denied". O roteiro tratou isso como erro, deu "Nada mais apagado" e RESULTADO: FALHOU, e a pasta do ensaio ficou inteira. É o problema conhecido deste PC com os registros de worktree.
- **Correção no `-Cleanup`:**
  1. Se o `git worktree remove` falha só por não apagar o registro em `.git\worktrees\<nome>`, e a pasta do worktree já sumiu, é AVISO: o roteiro segue, apaga a pasta do ensaio e imprime, com o caminho certo, o comando para o Guilherme limpar o registro (`attrib -R -P "<registro>\*" /S /D; Remove-Item -Recurse -Force "<registro>"`). Qualquer outra falha do `remove` continua parando tudo.
  2. Se o worktree descartável já não existe (um `-Cleanup` repetido), segue também. O registro que sobrou é achado pelo `gitdir` que aponta para `repo\`, ou, quando o `gitdir` já sumiu (como neste caso), por um nome `repo`/`repoN` sem `gitdir`. Uma pasta `repo\` que existe sem ser worktree registrado para tudo.
  3. Nunca `--force`. A marca `.pw-ensaio-l41` e o Sandbox fechado continuam conferidos.
- **Provas, sem tocar na pasta real do ensaio:**
  - Um trecho mínimo no PowerShell 5.1 mostrou que a leitura casa com a mensagem exata do erro (o registro `C:\Users\guidc\OneDrive\Projetos Tech\pitwall-hud\.git\worktrees\repo`) e não casa com o erro de "modified or untracked files".
  - Na escolha do registro: o `repo` sem `gitdir` e um `repo1` com o `gitdir` deste ensaio contam como sobra; o `l41-ensaio-atualizacao` e o `pitwall-hud-teste` não.
  - `-Prepare` e `-Cleanup` em `%TEMP%\pw-ensaio-l41-prova3`, no caminho normal: RESULTADO: OK.
- **Efeito colateral.** O `git worktree add` desse `-Prepare` podou o registro órfão `repo` do ensaio do Orquestrador, que estava sem `gitdir`, e reaproveitou o nome. O `-Cleanup` de teste então o removeu sem "Permission denied". Hoje o `.git\worktrees` tem só o `l41-ensaio-atualizacao` e o `pitwall-hud-teste`: o Guilherme não precisa mais limpar o `repo`. Por isso o caminho do AVISO não rodou de ponta a ponta; ficou provado só pelo trecho mínimo.
- **O que vai acontecer na pasta do ensaio:** o `-Cleanup`, rodado de novo, cai no caso 2 (o worktree não existe nem está registrado) e apaga a pasta do ensaio com RESULTADO: OK.
