; The installer: for one user, without administrator rights. Compiled by New-Installer.ps1, which gives every value.
[Setup]
AppId={#AppFileName}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppRepository}
AppSupportURL={#AppRepository}/issues
VersionInfoVersion={#AppVersion}
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppFileName}
; Always the same place. PrepareToInstall refuses it when it holds the copy without installation.
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
DisableReadyPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion={#AppMinWindows}
; Held by the installed app while it runs.
AppMutex={#AppFileName}.installed
SetupIconFile={#Root}\assets\app.ico
WizardSmallImageFile={#Pictures}\small.png
WizardSmallImageFileDynamicDark={#Pictures}\small.png
WizardImageFile={#Pictures}\side.png
WizardImageFileDynamicDark={#Pictures}\side.png
UninstallDisplayIcon={app}\{#AppFileName}.exe
UninstallDisplayName={#AppName}
WizardStyle=modern dynamic
Compression=lzma2/max
SolidCompression=yes
SourceDir={#Files}
OutputDir={#Output}
OutputBaseFilename={#OutputName}

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Messages]
en.WizardSelectTasks=Install {#AppName}
en.SelectTasksDesc=For your account only, without administrator rights.
en.SelectTasksLabel2=The app is added to your Start menu. You can also have:
en.FinishedHeadingLabel={#AppName} is installed
en.FinishedLabelNoIcons=You will find it in your Start menu.
en.FinishedLabel=You will find it in your Start menu.
en.ClickFinish=
fr.WizardSelectTasks=Installer {#AppName}
fr.SelectTasksDesc=Pour votre compte uniquement, sans droits d’administrateur.
fr.SelectTasksLabel2=L’application est ajoutée à votre menu Démarrer. Vous pouvez aussi avoir :
fr.FinishedHeadingLabel={#AppName} est installé
fr.FinishedLabelNoIcons=Vous le trouverez dans votre menu Démarrer.
fr.FinishedLabel=Vous le trouverez dans votre menu Démarrer.
fr.ClickFinish=

[CustomMessages]
en.OpenApp=Open {#AppName}
fr.OpenApp=Ouvrir {#AppName}
en.DeleteData=Also delete your settings, your list of printers, your ink history and any scans you have not saved?%n%nChoose No to find them again if you reinstall the app.
fr.DeleteData=Supprimer aussi vos réglages, votre liste d’imprimantes, votre suivi d’encre et vos numérisations non enregistrées ?%n%nChoisissez Non pour les retrouver si vous réinstallez l’application.
en.HoldsPortable=The folder %1 holds a copy of the app that needs no installation, with its own settings. Move it elsewhere, then start again.
fr.HoldsPortable=Le dossier %1 contient une copie de l’application sans installation, avec ses propres réglages. Déplacez-la, puis recommencez.
en.NewerInstalled=A newer version is already installed: %1. There is nothing to do.
fr.NewerInstalled=Une version plus récente est déjà installée : %1. Il n’y a rien à faire.

[Tasks]
Name: "desktop"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "*"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\{#AppFileName}.exe"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#AppFileName}.exe"; Tasks: desktop

[Run]
Filename: "{app}\{#AppFileName}.exe"; Description: "{cm:OpenApp}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; What an update that was cut short may leave.
Type: files; Name: "{app}\*.update-old"
Type: files; Name: "{app}\*.update-new"
; What a later version may have added: this list is the one of the version that was installed first.
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.exe"
Type: files; Name: "{app}\*.md"
Type: files; Name: "{app}\*.txt"
Type: dirifempty; Name: "{app}"

[Code]
// Nothing else is asked after this page.
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Installed: String;
  Old, New: Int64;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\portable.txt')) then
    Result := FmtMessage(CustomMessage('HoldsPortable'), [ExpandConstant('{app}')])
  // The app replaces itself: the version in place may be newer than this installer.
  else if FileExists(ExpandConstant('{app}\{#AppFileName}.exe')) and
    RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppFileName}_is1', 'DisplayVersion', Installed) and
    StrToVersion(Installed, Old) and StrToVersion('{#AppVersion}', New) and (ComparePackedVersion(Old, New) > 0) then
    Result := FmtMessage(CustomMessage('NewerInstalled'), [Installed]);
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Data: String;
begin
  // Without anyone to answer, everything is kept.
  if (Step <> usPostUninstall) or UninstallSilent then Exit;
  Data := ExpandConstant('{localappdata}\{#AppFileName}');
  if DirExists(Data) and (MsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    DelTree(Data, True, True, True);
end;
