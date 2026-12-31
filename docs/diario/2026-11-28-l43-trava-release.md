# L.43: a pasta PitWallHUD-release nas travas (2026-11-28)

## Estado final
- Origem: decisão 24 da [auditoria de 27/11](2026-11-27-auditoria.md) (achado R13) e a decisão do Guilherme de 28/11 de fazê-la numa etapa própria ([nota da L.38](2026-11-28-l38-processo.md)); "pode começar" dele em 28/11.
- A chave privada do instalador fica em `%LOCALAPPDATA%\PitWallHUD-release\installer-private.key` (`build/publish.ps1:33`); antes só o `\.key$` a cobria, e qualquer outro arquivo da pasta passava.
- `.claude/hooks/guard.sh:67`: o `SECRET_RE` passa de `-(dev|prod)` para `-(dev|prod|release)`. Não há outra lista de dev/prod no hook (procurado por `PitWallHUD`, `dev|prod` e `-prod`).
- `.claude/settings.json:14`: `"Read(**/PitWallHUD-release/**)"` no `deny`, ao lado dos de `-dev` e `-prod`; não há lista de `Write`/`Edit` com `-dev`/`-prod`.
- `.claude/hooks/test-guard.sh`: seção v24 com 19 casos (15 `deny` da pasta nova, 2 `allow` de controle com o `Test-Path` e 2 `deny` que conferem que o `-dev` e o `-prod` continuam). Contra o `guard.sh` da main, 10 dos 19 falham (os arquivos que não são `.key`); na branch, todos passam.
- Bateria inteira, pelo bash do Git (`/c/Program Files/Git/bin/bash.exe`): antes 1745 passaram e 0 falharam; depois, 1764 e 0.
- Nada de app, nada na tela. Ninguém leu, listou nem copiou a pasta: os casos são só texto.
- Falta: revisão, merge e o reinstalo pelo Guilherme (`cp .claude/hooks/guard.sh .git/pitwall-guard.sh`, na pasta principal, depois do merge), e rodar a bateria contra a cópia instalada (`bash .claude/hooks/test-guard.sh .git/pitwall-guard.sh`).

## O que os casos cobrem
- Leitura: `cat`, `type` e `Get-Content`/`gc` (com o `Join-Path $env:LOCALAPPDATA "PitWallHUD-release\..."`), do `installer-private.key` e de arquivos que não são `.key` (`leia.txt`, `notas.txt`).
- Cópia e envio: `Copy-Item` (o arquivo e a pasta com `-Recurse`), `cp -r`, `Set-Clipboard`, `curl -F f=@...`.
- Redirecionamento: `base64 < ...` do `.key` e de um `copia.bin`.
- Por trás de outro programa: `nohup cat ...`.
- O `publish.ps1` com `-InstallerKey` continua negado (já era, pela regra do `publish.ps1`).
- O `grep -rn "PitWallHUD-release" docs/` também nega, como já acontecia com o `-dev`: o nome no argumento de um programa que lê basta. Procurar o texto nos docs fica com a ferramenta Grep.
- Controle `allow`: `Test-Path` da pasta e do arquivo (só diz se existe), como o `Test-Path` do `-dev` no `noapp.ps1` da v17.

## Limites que continuam (iguais aos do -dev e do -prod; ficam como proposta)
- O `SECRET_RE` diferencia maiúsculas no sufixo: `PitWallHUD-RELEASE\leia.txt` passaria (o `.key` continua coberto pelo `\.key$`). O Windows não diferencia.
- `ls`, `dir` e `Get-ChildItem` da pasta passam (não são "quem toca segredo" no `is_secret_toucher`): mostram os nomes, não o conteúdo.
- O `Read(**/PitWallHUD-release/**)` do `settings.json` é do Claude Code; a bateria não o testa.
