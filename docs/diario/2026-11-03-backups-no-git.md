# Backups do PitWall.Settings no git (2026-11-03)

Correção urgente (`etapa/backups-no-git`), aprovada pelo Guilherme em 2026-11-03.

- **O que aconteceu:** o `.gitignore` veio do modelo do Visual Studio no primeiro commit (`69424dd`, 2026-10-06), com
  a regra `Backup*/` para as cópias que o VS faz ao atualizar um projeto antigo. Ela também pega
  `src/PitWall.Settings/Backups/`, e os três arquivos de código dessa pasta (`BackupArchive.cs`, `BackupFolder.cs`,
  `ImportPlanner.cs`) nunca entraram no git. O `git status` não os mostrava, então ninguém notou.
- **Desde quando:** desde o commit `69c80e9` (2026-10-09, "Backup: exportar e importar .pwhud, restaurar e automático
  (8.2)"), que criou `BackupService.cs`, `BackupTests.cs` e a mudança no `AppSettings.cs` que usam esses tipos. Nenhum
  commit do histórico contém a pasta.
- **Consequência:** o `pitwall-src` estava sem esses arquivos; um clone limpo de qualquer commit desde `69c80e9` não
  compila (CS0234/CS0246 em `AppSettings.cs` e `BackupTests.cs`). Eles existiam só neste disco, sem cópia; o que mudou
  neles depois de 09/10 (o `BackupArchive.cs` foi editado em 24/10) também não tem histórico.
- **Correção:** exceção `!src/PitWall.Settings/Backups/` logo depois de `Backup*/`, com um comentário; os três arquivos
  entraram sem nenhuma mudança. Lidos antes do commit: nada de chave, token, e-mail ou caminho pessoal.
- **Prova:** clone local da branch numa pasta nova em `%TEMP%` (fora do OneDrive), `dotnet build` e `dotnet test`
  verdes lá; pasta apagada no fim.
- Fica para a auditoria: conferir de tempos em tempos `git status --ignored` atrás de código ignorado por engano.
