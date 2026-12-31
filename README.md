# PitWall HUD

Overlays leves para simuladores de corrida (iRacing primeiro), em C# / .NET 10 / WPF.

**Grátis, sem chave de licença nem ativação, sem conta. Código aberto, sob a GPL-3.0 ou posterior.**

- Site: https://guiracing.app/pitwall-hud/
- Download: [última versão](https://github.com/Guidcruz/pitwall-hud/releases/latest) (Windows 10 e 11, 64 bits)
- Problemas e ideias: [Issues](https://github.com/Guidcruz/pitwall-hud/issues)

Os 9 overlays: Standings, Relative, Inputs, Combustível, Sessão e clima, Delta, Radar, Mapa da pista e Setores. O app
só usa a internet para buscar atualizações no GitHub: não envia telemetria nem dado nenhum.

## Licença
Copyright (C) 2026 Guilherme Cruz. O PitWall HUD é software livre: você pode usar, estudar, mudar e redistribuir,
sob os termos da [GNU General Public License v3](LICENSE), ou, a seu critério, qualquer versão posterior
(`GPL-3.0-or-later`). Quem distribuir uma versão mudada tem de entregar o código dela, sob a mesma licença.

### Nome e marca
"Gui Racing Apps", "PitWall HUD" e os logos **não fazem parte da licença**. Um fork publicado precisa de outro nome e de
outro logo.

### Material de terceiros (fora da GPL)
Os logos dos fabricantes e os mapas de pistas convertidos do iRacing são de terceiros e seguem com os donos deles; as
bandeiras são domínio público e as fontes são OFL. A lista completa, com as licenças das bibliotecas, está em
[`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt). iRacing é marca registrada da iRacing.com Motorsport
Simulations, LLC; este é um projeto independente.

## Ajudar
- **Problema ou ideia:** abra uma [issue](https://github.com/Guidcruz/pitwall-hud/issues/new/choose) ("Reportar problema"
  ou "Sugerir recurso"; os botões da Ajuda do app abrem a mesma página). Diga a versão do app, a do Windows e os passos
  para repetir. Se quiser, anexe o relatório de diagnóstico (Ajuda → Gerar relatório de diagnóstico, um .zip sem dados
  pessoais). Uma issue é pública: não coloque senhas nem dados pessoais.
- **Código:** abra um pull request. Leia antes o `CLAUDE.md` (regras do projeto) e o `docs/roadmap.md`.
- **Doar:** no [Ko-fi](https://ko-fi.com/guilhermecruz). Doar é gratidão: não libera nada, e o app não pede.

## Como instalar

1. Na [última versão](https://github.com/Guidcruz/pitwall-hud/releases/latest), em *Assets*, baixe o
   `PitWallHUD-Setup-<versão>.exe`.
2. Se o navegador avisar que o arquivo não é baixado com frequência, escolha **Manter**.
3. Abra o arquivo. Se aparecer **"O Windows protegeu o computador"**, clique em **Mais informações** e depois em
   **Executar assim mesmo**. Se o Windows bloquear sem essa opção, veja
   [Bloqueado, sem "Executar assim mesmo"?](#bloqueado-sem-executar-assim-mesmo) abaixo.
4. O instalador não pede administrador: instala só para o seu usuário. As versões seguintes o próprio app baixa e
   instala, fora das corridas (Sobre → Atualizar automaticamente, que já vem ligado).

### Por que o Windows avisa?

O PitWall HUD é gratuito e não tem certificado de assinatura de código, que é pago todo ano. Sem ele, o Windows mostra
"Editor desconhecido" para qualquer programa que ainda conhece pouco. O aviso não quer dizer que o Windows encontrou
algo de errado no arquivo.

### Conferir o arquivo (opcional)

As notas de cada versão trazem o SHA-256 do instalador (o mesmo do arquivo `.sha256`). No PowerShell, na pasta do
download:

```powershell
Get-FileHash .\PitWallHUD-Setup-0.1.0.exe
```

O `Hash` tem de ser igual ao publicado (maiúsculas ou minúsculas, tanto faz).

### Bloqueado, sem "Executar assim mesmo"?

Então o **Controle Inteligente de Aplicativos** (Smart App Control) do Windows 11 está ligado. Ele bloqueia todo
programa sem assinatura paga e não aceita exceção para um programa só, então o PitWall HUD não instala nem abre com ele
ligado. É a mesma causa quando o app já está instalado, não abre e o Windows avisa "Parte deste aplicativo foi
bloqueado".

Para usar o PitWall HUD, desligue o Controle Inteligente de Aplicativos:

1. Abra **Segurança do Windows** (procure no menu Iniciar).
2. Entre em **Controle de aplicativos e do navegador** → **Configurações do Controle Inteligente de Aplicativos**.
3. Escolha **Desligado**.
4. Abra o instalador (ou o app) de novo.

O antivírus do Windows continua ligado; sai só essa verificação de assinatura. Nas versões recentes do Windows 11 dá
para religar na mesma tela; nas anteriores, a Microsoft só permitia religar reinstalando o Windows. Desligar ou não é
decisão sua.

---

## How to install

1. From the [latest release](https://github.com/Guidcruz/pitwall-hud/releases/latest), under *Assets*, download
   `PitWallHUD-Setup-<version>.exe`.
2. If your browser says the file isn't commonly downloaded, choose **Keep**.
3. Open it. If **"Windows protected your PC"** shows up, click **More info**, then **Run anyway**. If Windows blocks
   it with no such option, see **Blocked, no "Run anyway"?** below.
4. The installer doesn't ask for admin rights: it installs for your user only. The app downloads and installs later
   versions by itself, outside of races (About → Update automatically, on by default).

**Why the warning?** PitWall HUD is free and has no code-signing certificate, which costs money every year. Without
one, Windows shows "Unknown publisher" for any program it doesn't know well yet. It doesn't mean Windows found anything
wrong with the file.

**Check the file (optional):** each release lists the installer's SHA-256 (same as the `.sha256` file). In PowerShell,
`Get-FileHash .\PitWallHUD-Setup-0.1.0.exe` must show the same hash.

**Blocked, no "Run anyway"?** Windows 11 **Smart App Control** is on. It blocks every program without a paid signature
and allows no per-app exception, so PitWall HUD can't be installed or opened while it's on. Same cause when the app is
installed but won't open and Windows says "Part of this app has been blocked". To use PitWall HUD, turn it off:

1. Open **Windows Security** (search for it in the Start menu).
2. Go to **App & browser control** → **Smart App Control settings**.
3. Choose **Off**.
4. Open the installer (or the app) again.

Windows' antivirus stays on; only this signature check goes away. On recent Windows 11 versions you can turn it back on
in the same place; on earlier ones, Microsoft only allowed turning it back on by reinstalling Windows. It's your call.

## Por onde começar (quem vai mexer no código)
1. Leia `CLAUDE.md` (contexto e regras do projeto).
2. Veja o plano em `docs/roadmap.md` (as notas de andamento em `docs/diario/`, as decisões em `docs/decisoes.md`).
3. Pegue uma etapa por vez. O roadmap diz em que ponto estamos e o que é futuro.

## Conteúdo
```
LICENSE                         GNU GPL v3 (texto oficial)
THIRD-PARTY-NOTICES.txt         bibliotecas de terceiros e o que fica fora da GPL
CLAUDE.md                       contexto e regras do projeto
docs/
  00-visao-geral.md             produto, princípios, tudo grátis, código aberto
  01-arquitetura.md             solução, modelo de dados, threads, janelas, persistência, atalhos
  02-design-system.md           cores, acentos, tipografia, componentes
  03-telas-app.md               gerenciador, configurações, backup, ajuda, sobre, introdução, modo edição
  04-overlays.md                os 9 overlays: elementos, opções, padrões
  05-calculos.md                todas as fórmulas com exemplos numéricos
  06-dados-iracing-sdk.md       variáveis do SDK por funcionalidade
  08-roadmap-etapas.md          aponta para roadmap.md, diario/ e decisoes.md
  09-textos-i18n.md             idiomas e chaves de texto
  10-testes-qualidade.md        testes unitários obrigatórios e checklist
  11-casos-especiais.md         treino/quali, amarela/SC, equipe, desconexão, DPI, riscos
  roadmap.md                    etapas 0–10 com caixas e critérios de aceite, por versão, e o futuro
  decisoes.md                   decisões: data, porquê, onde se reflete
  diario/                       notas de andamento, medições, o que falta conferir no jogo
design/
  README.md                     como usar os mockups
  tokens.json                   tokens de design
  mockups/*.dc.html             fontes das 11 telas do protótipo
```
(Não há mais o `07`, o `12` e o `13`: eram da licença e do servidor de apoio, que saíram no GR-020.)

## Gerar uma versão
`./build/publish.ps1` roda os testes, publica o app autocontido em `artifacts/publish` e gera o instalador
(`artifacts/PitWallHUD-Setup-<versão>.exe` + `.sha256`) se o Inno Setup 6 estiver instalado; sem ele, um `.zip`.
A versão que vai para os usuários também leva a assinatura do projeto (`.sig`), que só quem mantém o projeto tem.
Detalhes em `docs/01-arquitetura.md` › Distribuição e atualização.

## Pré-requisitos
- Windows 10/11, .NET 10 SDK, VS Code com C# Dev Kit.
- iRacing instalado para testes reais (ou gravações do `tools/ReplayRecorder`).
- Jogo em **janela sem bordas** para os overlays aparecerem por cima.
