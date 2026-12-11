[Setup]
AppName=HTML إلى APK و exe خفيف 
AppVersion=1.0.0
AppPublisher=@CortX_Team
DefaultDirName={localappdata}Programs${safeName}
DefaultGroupName=HTML إلى APK و exe خفيف 
PrivilegesRequired=lowest
OutputDir=installer_out
OutputBaseFilename=app
SetupIconFile=app.ico
UninstallDisplayIcon={app}${safeName}.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "win_out*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}${displayAppName}"; Filename: "{app}${safeName}.exe"
Name: "{autodesktop}${displayAppName}"; Filename: "{app}${safeName}.exe"

[Run]
Filename: "{app}${safeName}.exe"; Description: "Launch HTML إلى APK و exe خفيف "; Flags: nowait postinstall skipifsilent
