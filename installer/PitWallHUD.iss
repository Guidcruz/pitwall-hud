; Instalador do PitWall HUD (Inno Setup 6). Quem chama é o build/publish.ps1, que passa a versão e as pastas:
;   ISCC /DAppVersion=0.2.0 /DFileVersion=0.2.0 /DPublishDir=..\artifacts\publish /DOutputDir=..\artifacts installer\PitWallHUD.iss
;
; - Instala só para o usuário atual, sem pedir administrador, em %LOCALAPPDATA%\Programs\PitWall HUD.
;   Assim a atualização automática roda o instalador sem o aviso do UAC.
; - Desinstalar apaga o cache de atualizações e pergunta se apaga também os dados (Documentos\PitWallHUD); o padrão é
;   Não, e a desinstalação silenciosa nunca apaga.
; - Atualização automática (UpdateService): o app abre o instalador com /UPDATE=1 e fecha; o instalador espera ele
;   terminar de fechar. /RELAUNCH=1 abre o app de novo no fim; /AUTOSTART=1 abre como se fosse pelo Windows.

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifndef FileVersion
  #define FileVersion AppVersion
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif
; A pasta de dados que o desinstalador oferece apagar; outra só para testar a pergunta sem mexer nos dados de verdade.
#ifndef UserDataDir
  #define UserDataDir "{userdocs}\PitWallHUD"
#endif
#define AppName "PitWall HUD"
#define AppExe "PitWallHUD.exe"
; O mesmo nome do SingleInstance.DefaultName no app.
#define AppMutex "PitWallHUD"

[Setup]
AppId={{1D530446-65FE-4B10-990B-A0B4B02A5DE3}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Guilherme Cruz
VersionInfoVersion={#FileVersion}
VersionInfoProductVersion={#FileVersion}
VersionInfoProductTextVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
; A pasta é sempre a mesma: o [InstallDelete] abaixo limpa as DLLs da versão anterior nela.
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 1809 ou mais novo (a memória mostrada no rodapé usa uma API dessa versão).
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename=PitWallHUD-Setup-{#AppVersion}
SetupIconFile=..\src\PitWall.App\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
AppMutex={#AppMutex}
CloseApplications=yes
RestartApplications=no
#ifdef SignTool
SignTool={#SignTool}
SignedUninstaller=yes
#endif

[Languages]
; O primeiro é o padrão quando o Windows está em outro idioma (docs/09: qualquer outro → inglês).
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
; %1 = a pasta de dados.
english.DeleteUserData=Also delete your settings and data (profiles, track maps, fuel history)?%n%n%1%n%nIf you plan to install again, choose No and everything will still be there.
brazilianportuguese.DeleteUserData=Apagar também suas configurações e dados (perfis, traçados das pistas, histórico de consumo)?%n%n%1%n%nSe for instalar de novo, escolha Não e tudo continua lá.
spanish.DeleteUserData=¿Borrar también tu configuración y tus datos (perfiles, trazados de las pistas, historial de consumo)?%n%n%1%n%nSi vas a instalarlo de nuevo, elige No y todo seguirá ahí.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; O app é autocontido (leva o .NET junto): DLLs de uma versão anterior que não vêm mais não podem ficar para trás.
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\*.json"
Type: filesandordirs; Name: "{app}\en"
Type: filesandordirs; Name: "{app}\es"
Type: filesandordirs; Name: "{app}\pt-BR"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; A licença do PitWall HUD (GPL-3.0-or-later), direto da raiz do repositório, ao lado do THIRD-PARTY-NOTICES.txt;
; com o .txt, o Windows abre no Bloco de Notas. Sem o arquivo, o ISCC para.
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExe}"; Parameters: "{code:RelaunchArguments}"; Flags: nowait; Check: ShouldRelaunch

[UninstallDelete]
; Só o cache (instaladores baixados); as configurações em Documentos ficam.
Type: filesandordirs; Name: "{localappdata}\PitWallHUD"

[Code]
function IsUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

function ShouldRelaunch(): Boolean;
begin
  Result := WizardSilent() and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

function RelaunchArguments(Param: String): String;
begin
  if ExpandConstant('{param:AUTOSTART|0}') = '1' then
    Result := '--autostart'
  else
    Result := '';
end;

function InitializeSetup(): Boolean;
var
  Tries: Integer;
begin
  // Atualização automática: o app abre o instalador e fecha logo em seguida; espera até 30 s ele terminar.
  if IsUpdate() then
  begin
    Tries := 0;
    while CheckForMutexes('{#AppMutex}') and (Tries < 60) do
    begin
      Sleep(500);
      Tries := Tries + 1;
    end;
  end;
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir, Question: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // "Iniciar com o Windows" (StartupRegistration no app) sai junto.
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PitWallHUD');

    // A mesma pasta do AppPaths.Default (Documentos, mesmo quando está no OneDrive). Só pergunta com a janela aberta.
    DataDir := ExpandConstant('{#UserDataDir}');
    if not UninstallSilent() and DirExists(DataDir) then
    begin
      Question := FmtMessage(CustomMessage('DeleteUserData'), [DataDir]);
      if MsgBox(Question, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
