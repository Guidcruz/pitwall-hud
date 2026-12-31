# L.30 Assinatura do instalador (2026-11-24)

_Andamento (2026-11-24)_

L.30 do roadmap, item 6 da auditoria geral de 23/11 (decisão 3; achados C1 e R9 da
[nota da auditoria](2026-11-23-auditoria.md)). Aprovada pelo Guilherme em 24/11 ("pode começar"), caminho completo.
Branch `etapa/l30-assinatura`, criada da `main` em `4d9bc7d`, no worktree `C:\Users\guidc\pw-wt\l30-assinatura`. Nada
foi aberto na tela e nenhum roteiro de `tools/qa` rodou (só a conferência a seco do roteiro mudado). Nenhuma chave de
produção foi gerada, lida ou pedida: os testes e a conferência dos comandos novos usaram chaves descartáveis.

## As decisões do Guilherme (24/11, "Recomendado")

1. Chave Ed25519 **nova, só do instalador**, separada da chave da licença.
2. O Guilherme gera a chave no terminal dele (`LicenseTool installer-keygen`), num arquivo fora do OneDrive; a pública
   vai embutida no app; o `publish.ps1` recebe só o caminho da privada; os testes usam uma chave descartável.
3. Release sem `.sig` ou com assinatura que não confere: o app recusa a instalação, apaga o arquivo baixado e mostra o
   aviso com o link para baixar pela página, sem cair no SHA-256 sozinho.

As três estão no `docs/decisoes.md`, e a de 23/11 (assinar com Ed25519) passou de "A fazer" para a L.30.

## O que mudou

- **O que é assinado.** A mensagem `pitwall-installer-v1\n<versão>\n<SHA-256 em hexa minúsculo>`, em UTF-8, e não o
  arquivo inteiro (`InstallerEd25519`, em `PitWall.Online`). Dois motivos: o Ed25519 lê a mensagem duas vezes, então
  assinar os ~65 MB pediria o instalador inteiro na memória do app; e a versão na mensagem impede que um instalador
  velho, assinado de verdade, seja servido como se fosse de uma versão nova. O domínio na primeira linha separa esta
  assinatura de qualquer outra. O `.sig` é a assinatura (64 bytes) em base64 numa linha, ao lado do `.sha256`.
- **O Ed25519 comum.** O `PitWall.Licensing` ganhou o `Ed25519` (assinar, conferir, par novo, pública de uma privada),
  usado pela licença e pelo instalador; o `LicenseFile` passou a usar ele, sem mudar o formato do `.pwlic`. Nenhum
  pacote novo: é o BouncyCastle que já estava lá. O grafo de projetos não mudou (o `PitWall.Online` já referenciava o
  `PitWall.Licensing`); o `LicenseTool` e o `FakeSupportServer` passaram a referenciar o `PitWall.Online`.
- **A chave no app.** `InstallerKeys.Production`, hoje com o marcador `InstallerKeys.Pending` (a lista fica vazia e
  toda atualização é recusada). O `InstallerKeysTests.A_release_build_has_the_real_installer_key` falha no build
  Release enquanto for o marcador, e o `publish.ps1` testa em Release; no Debug passa. Só no Debug,
  `PITWALL_UPDATE_KEY=<pública>` aceita a mais a pública de uma chave de teste (os roteiros); o Release ignora a
  variável. Um teste confere que a chave do instalador não é nenhuma das da licença. Ao abrir com o marcador, o log diz
  "A chave pública do instalador ainda é o marcador: toda atualização baixada será recusada".
- **O download** (`UpdateClient.DownloadAsync`). O `Pick` continua achando a versão sem o `.sig` (com `Signature`
  nulo), para a tela poder dizer que ela foi recusada. Depois do `.sha256`: sem o anexo `.sig`, ou com o `.sig` em
  404 ou vazio, `Unsigned`, sem baixar o instalador; um `.sig` que não é assinatura, `BadSignature`, também sem baixar;
  erro do servidor ao buscar o `.sig` (fora o 404), `Failed`, como hoje. Com o instalador baixado, o SHA-256 e depois a
  assinatura; se não confere, o `.part` é apagado e o resultado é `BadSignature`. Com tudo certo, o `.sig` fica ao lado
  do instalador (`<instalador>.sig`).
- **Antes de instalar** (`UpdateService.Launch`), a assinatura é conferida de novo com o `.sig` guardado
  (`UpdateClient.VerifyInstaller`), junto do SHA-256 e do Authenticode, que continua como camada extra. Ao abrir, um
  download antigo sem o `.sig` ao lado é descartado. A limpeza da pasta de atualizações guarda o `.sig` do instalador
  pendente.
- **A recusa** (`UpdateState.Rejected`). O log diz "Instalador da versão 99.0.0 recusado: Unsigned (sem .sig ou
  assinatura que não confere); nada instalado e o download apagado" (ou `BadSignature`); o Sobre mostra "a versão {0}
  foi recusada: o instalador não tem a assinatura do PitWall HUD", "Nada foi instalado e nada dela ficou no PC.
  Baixe a versão nova pela página do PitWall HUD." e o botão "Abrir a página de download", sem o "Baixar e instalar". A
  mesma versão não é baixada de novo na sessão (nem pela procura de 12 h, nem pelo botão); depois de abrir o app de
  novo, tenta outra vez (o Guilherme pode ter anexado o `.sig` que faltava). Os textos estão nos três `.resx`, sem
  "iRacing", e a resposta "Como o app atualiza?" da Ajuda agora fala da assinatura.
- **O `LicenseTool`** ganhou `installer-keygen --out <arquivo>` (grava a privada, imprime só a pública; recusa
  sobrescrever, o OneDrive e qualquer pasta dentro de um repositório git), `installer-check --private <arquivo>` (a
  privada é o par da pública embutida? código 4 com o marcador, 5 com outra chave), `installer-sign --private
  <arquivo> --file <instalador> --version <v>` (grava o `.sig`) e `installer-verify --file <instalador> --version <v>
  [--public <base64>]`. Nenhum comando imprime, copia ou registra uma privada.
- **O `build/publish.ps1`** tem o parâmetro `-InstallerKey` (padrão `%LOCALAPPDATA%\PitWallHUD-release\installer-private.key`).
  Antes do build: recusa sem o arquivo, com ele dentro do repositório ou do OneDrive, compila o `LicenseTool` em Release
  e roda o `installer-check`. Depois do `.sha256`: `installer-sign` e `installer-verify` (com a pública do app, como o
  app fará). O script só passa o caminho; nunca lê a chave.
- **O `FakeSupportServer`** (`--release`) ganhou `--installer-key <chave de teste>`, que serve o `.sig`, e `--bad-sig`,
  que assina com uma chave nova a cada execução; sem `--installer-key`, a release sai sem o `.sig`.
- **O roteiro `tools/qa/backup-profiles-updates.ps1`** ganhou três casos no grupo `updates`: `update-signed`,
  `update-unsigned` e `update-badsig`. O servidor de releases do roteiro passou a servir os arquivos dados (um
  instalador falso de 64 KB de bytes aleatórios, o `.sha256` e o `.sig`), e as releases dos casos antigos ganharam o
  anexo `.sig` (na porta 1, como os outros). A chave de teste de cada caso é gerada na pasta temporária do caso pelo
  `installer-keygen`, e só a pública vai ao app (`PITWALL_UPDATE_KEY`, conferida no ambiente do app); a pasta é apagada
  no fim. O "Baixar e instalar" só é clicado nesses três casos, depois de conferir o ambiente do app, o automático
  desligado e que todo link da release é do servidor do roteiro; "Instalar agora" e "Abrir a página de download"
  ficam na lista negra.
- **Docs:** `docs/01` (Distribuição e atualização, árvore de pastas), `docs/03` §6, `docs/10` (regra 9, atualizações,
  release, roteiros), `docs/11` (Desconexão e falhas), `tools/qa/README.md` e o "O app confere…" do
  `installer/README-releases.md` (o README do repositório público precisa ser atualizado pelo Guilherme). O `docs/07`
  não fala da conferência das atualizações e ficou como estava.

## Testes

Sem janela e sem rede (servidores de mentira em memória, chaves geradas na hora): `UpdateClientTests` (o `.sig` que
falta, em 404, vazio, em 500, ilegível; de outra chave, de outra versão e de outro arquivo, com o download apagado; sem
chave nenhuma; a conferência de novo antes de instalar com outra versão, arquivo mudado e `.sig` apagado),
`InstallerEd25519Tests` (a mensagem exata, o `.sig` de ida e volta, chave, versão e hash errados),
`InstallerKeysTests` (o marcador no Release, chave separada da licença, chave de teste só no Debug),
`Ed25519Tests` (Licensing) e `UpdateServiceSignatureTests` (App: o caminho inteiro até o Sobre; pronta com o `.sig`
certo; recusada sem `.sig`, com outra chave e com lixo, sem arquivo na pasta, com o aviso e sem baixar de novo na
sessão; o download antigo sem o `.sig` descartado ao abrir). O `UpdateService` passou a receber, opcional, o caminho do
`.exe` atual para a camada Authenticode: nos testes o processo é o `testhost.exe`, assinado pela Microsoft, e o
instalador falso seria recusado por ela.


## Decisões de implementação (confirmadas pelo Guilherme em 24/11, "recomendados")

As quatro propostas desta nota viraram decisão e estão no `docs/decisoes.md`:

1. O botão do aviso de recusa abre a página do projeto no site (`SitePageFor(Project)`, com o "Baixar para Windows"),
   e não a página da release, porque é a resposta das releases que não passou na conferência.
2. A versão recusada não é baixada de novo na mesma sessão; depois de abrir o app de novo, tenta outra vez.
3. Uma release sem o `.sig` aparece como versão nova (e é recusada no download), em vez de ser ignorada como uma sem o
   `.sha256`: assim a pessoa vê o aviso e o link.
4. `PITWALL_UPDATE_KEY` só no Debug, para os roteiros com chave de teste.

## Revisão 1 (24/11)

Aprovada com 2 DEVE e 7 NIT, todos corrigidos nesta branch.

- **DEVE 1, o `/release` e o auditor.** Com a exceção autorizada pelo Orquestrador nesta revisão (só Edit/Write, nada em
  `.claude/hooks/` nem nos `settings`): o `.claude/skills/release/SKILL.md` ganhou a pré-condição da pública de produção
  em `InstallerKeys` (`dotnet test -c Release` verde); no bloco A, o passo 2b exige o `.sig` e roda o
  `LicenseTool installer-verify` (Release) somando ao `$okSha`, com o mesmo "PARE: nada criado"; o `gh release create`
  anexa o `"$exe.sig"`, e o passo 4 lista os três arquivos; o bloco C baixa os três e roda o `installer-verify` no `.sig`
  baixado. O modo segurança do `.claude/agents/auditor.md` agora diz onde a conferência mora (`DownloadAsync`, o
  `VerifyInstaller` no `Launch`, a mensagem do `InstallerEd25519`), que a chave do instalador não é a da licença nem o
  marcador, e que a release leva os três arquivos.
- **DEVE 2, o `Launch` sem teste.** O `UpdateService` recebe, opcional, o jeito de abrir o instalador
  (`Func<ProcessStartInfo, bool>`); os testes passam um que só registra o pedido, e nenhum abre processo. Novos:
  `UpdateServiceSignatureTests.Launch_opens_the_verified_installer_without_a_real_process` (o pedido com o caminho e os
  argumentos, e o arquivo preso só para leitura enquanto isso) e `Launch_refuses_an_installer_that_no_longer_verifies`
  (o `.sig` trocado pelo de outra chave, o instalador mudado e o `.sig` apagado: devolve falso, não pede processo, apaga
  o instalador e o `.sig` e registra "Instalador baixado não confere mais; apagado"). O caso da outra chave só a
  assinatura Ed25519 pega: o SHA-256 e o Authenticode deixariam passar.
- **NIT 2 e 3, uma leitura só e o arquivo preso.** O `UpdateClient.OpenVerifiedInstaller` lê o instalador uma vez,
  confere o SHA-256 do `pending.json` e o Ed25519 com o mesmo hash, e devolve o arquivo aberto com `FileShare.Read`; o
  `Launch` o mantém aberto até o `Process.Start` (ninguém grava, troca nem apaga no meio). O `VerifyInstaller` passou a
  usar o mesmo caminho. Teste: `UpdateClientTests.The_verified_installer_stays_open_read_only_and_must_match_the_saved_hash`.
- **NIT 1:** o comentário do `InstallerSignature` (Authenticode) dizia que um build sem certificado "fica só com o
  SHA-256"; agora diz que é camada extra por cima do Ed25519.
- **NIT 4:** o `installer-check` e o `installer-sign` recusam a chave no OneDrive ou dentro de um repositório, como o
  `installer-keygen` (código 2).
- **NIT 5:** o `FakeSupportServer` recusa um `--installer-key` cuja pública esteja em `InstallerKeys.Production`.
- **NIT 6:** o detalhe da recusa dizia "o arquivo baixado foi apagado", que não vale quando não há `.sig` (nada foi
  baixado). Agora: "Nada foi instalado e nada dela ficou no PC." / "Nothing was installed and nothing of it was left on
  your PC." / "No se instaló nada y no quedó nada de ella en el PC."
- **NIT 7:** o `Ed25519.Verify` devolve falso, sem exceção, para uma chave de 32 bytes que não é ponto da curva (o
  BouncyCastle lançava `ArgumentException`). O teste `Ed25519Tests.A_key_that_is_not_a_curve_point_is_refused_without_an_exception`
  falhou sem a correção e passou com ela.

**O Release fica vermelho em 1 teste, de propósito:** até a pública de produção entrar, o `dotnet test -c Release`
falha só no `InstallerKeysTests.A_release_build_has_the_real_installer_key`; o Debug fica verde. O plano: o Guilherme
gera a chave depois desta rodada e o marcador é trocado antes do merge (uma linha em `ProductionText`, no
`src/PitWall.Online/InstallerKeys.cs`).

## Revisão 2 (25/11)

Aprovada. O Guilherme gerou o par de produção do instalador no terminal dele e mandou só a pública, escrita por ele
na conversa em 25/11/2026: `9avE7mEddT9MsKSZM2Z9R8wOqTyGki7BGYMmS7BZvKM=` (32 bytes em base64). Ela substituiu o
marcador `Pending` em `ProductionText` (`src/PitWall.Online/InstallerKeys.cs`), e o `IsPending` ficou falso. A privada
fica só com ele, em `%LOCALAPPDATA%\PitWallHUD-release\`; nenhum agente a leu nem rodou o `installer-check` contra ela,
e nenhum teste depende dela. Com a chave no código, o `dotnet test -c Release` voltou a ficar todo verde, e o aviso de
"Release vermelho de propósito" acima deixou de valer. O NIT da revisão 2: o `auditor.md` citava o `VerifyInstaller`
no `Launch`; agora cita o `OpenVerifiedInstaller`, numa leitura só e com o arquivo preso até abrir.

## Na tela (25/11)

Rodada pelo testador no `9dbebbe`, com o "pode rodar" do Guilherme, sem o jogo. **O app passou:** `update-signed`
("versão 99.0.0 pronta para instalar", o instalador e o `.sig` na pasta de atualizações, "Instalar agora" sem clique),
`update-unsigned` e `update-badsig` ("foi recusada", o botão "Abrir a página de download", nada na pasta, o log
"recusado: Unsigned"/"BadSignature", e no `badsig` sem novo download depois do "Verificar"), e o aviso de recusa em
pt-BR, en e es, nos temas escuro e claro.

**O roteiro tinha 2 bugs**, que derrubaram os casos novos na rodada com o roteiro do repositório (o testador só passou
com uma cópia corrigida no wrapper dele):

1. Nos casos `signed`, `unsigned` e `badsig` a lista tem uma release só; o `$items` deixava de ser lista e o
   `ConvertTo-Json -InputObject` do PowerShell 5.1 gerava um objeto `{...}`. O `UpdateClient` espera uma lista: dava
   `JsonException` e o app mostrava "não deu para procurar agora" ("Failed"). Correção: `-InputObject @($items)`, o
   único `ConvertTo-Json` do roteiro.
2. No `update-signed`, o passo "na pasta de atualizações: o instalador, o .sig e o pending.json" comparava com `-ceq`
   contra uma ordem fixa, mas o `Sort-Object` ignora maiúsculas e punha o `pending.json` primeiro. Correção: a lista
   ordenada com `[StringComparer]::Ordinal`.

As duas foram reproduzidas e conferidas no PowerShell 5.1 sem abrir o app. O roteiro ganhou também `-Language
Portuguese|English|Spanish` e `-Theme Dark|Light` (padrão Português e escuro), que gravam o idioma e o tema no
`settings.json` temporário e leem os textos do `.resx` do mesmo idioma, como o wrapper do testador fazia; conferidos nos
casos de atualização, e os outros casos foram feitos em Português. `ensure-bom` e `dry-check.ps1` OK.

**Segunda rodada, no `4cc8a5d`, com o roteiro do repositório** (testador, "pode rodar" do Guilherme de 25/11, sem o
jogo): `-Case updates` PASSOU, 75 passos nos 7 casos (`update-offline`, `update-current`, `update-new`, `update-beta`,
`update-signed`, `update-unsigned` e `update-badsig`); `-Case update-unsigned` PASSOU com 14 passos em cada uma das 6
combinações de `-Language Portuguese|English|Spanish` × `-Theme Dark|Light`. Sem `[ERR]` nem `[FTL]` no log, nenhuma
caixa `#32770`, nenhum processo do instalador falso; "Instalar agora", "Abrir a página de download" e "Ver novidades"
nunca clicados. Prints em `%TEMP%\pitwall-l30-shots3\`.

Fica para o olho do Guilherme: os 6 prints do aviso de recusa (corte e contraste nos dois temas); o aviso aparece duas
vezes, na linha da versão no topo e no cartão Atualizações, como nos outros estados de atualização; e clicar de verdade
em "Abrir a página de download".

## Falta

- O olho do Guilherme nos 6 prints do aviso e o clique de verdade em "Abrir a página de download" (acima).
- A primeira conferência do par de verdade é na release: o `publish.ps1` roda o `installer-check` com a privada, no
  terminal do Guilherme.
- O `dry-check.ps1` no `build/publish.ps1` não rodou daqui (a trava bloqueia qualquer comando que cite o script); o
  BOM dele foi conferido pelo `ensure-bom.ps1`, que olha todos os `.ps1`. Nas revisões 1 e 2 o `publish.ps1` não mudou.
