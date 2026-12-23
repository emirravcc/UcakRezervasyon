; Inno Setup betiği: kurulum\cikti\GokyuzuKurulum.exe üretir
[Setup]
AppId={{7B0C2B0E-5D0B-4C39-9E0B-5E2B6D1F4A11}
AppName=Gökyüzü Uçak Rezervasyon Otomasyonu
AppVersion=1.0.0
DefaultDirName={autopf}\GokyuzuRezervasyon
DefaultGroupName=Gökyüzü Rezervasyon
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=cikti
OutputBaseFilename=GokyuzuKurulum
SetupIconFile=..\src\UcakRezervasyon\Kaynaklar\uygulama.ico
UninstallDisplayIcon={app}\UcakRezervasyon.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "masaustu"; Description: "{cm:CreateDesktopIcon}"

[Files]
Source: "..\yayin\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\Gökyüzü Rezervasyon"; Filename: "{app}\UcakRezervasyon.exe"
Name: "{autodesktop}\Gökyüzü Rezervasyon"; Filename: "{app}\UcakRezervasyon.exe"; Tasks: masaustu

[Run]
Filename: "{app}\UcakRezervasyon.exe"; Description: "{cm:LaunchProgram,Gökyüzü Rezervasyon}"; Flags: nowait postinstall skipifsilent
