; Builds the Windows setup program from the self-contained publish output (Inno Setup 6.3+).
; Usage: ISCC.exe /DAppVersion=1.0.1 /DArch=x64 /DSourceDir=<publish-dir> /DOutputName=<file name without .exe> scripts\windows-installer.iss
; Arch is x64 or arm64. The result is written to the repository root.

#if !Defined(AppVersion) || !Defined(Arch) || !Defined(SourceDir) || !Defined(OutputName)
  #error Pass AppVersion, Arch, SourceDir and OutputName with /D
#endif

[Setup]
; Never change AppId: it is how a new version finds and replaces the installed one.
AppId={{8C1B0F52-6C0E-4E0B-9B0C-5D9C2B7A41E3}
AppName=Appium Setup Manager
AppVersion={#AppVersion}
AppPublisher=Raymond Maharjan
AppPublisherURL=https://github.com/rays63/Appium-Setup-Manager
; Installs for the current user, so no administrator rights are needed.
PrivilegesRequired=lowest
DefaultDirName={autopf}\Appium Setup Manager
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
SetupIconFile=..\src\AppiumSetupManager\Assets\Icons\app.ico
UninstallDisplayIcon={app}\AppiumSetupManager.exe
OutputDir=..
OutputBaseFilename={#OutputName}
WizardStyle=modern
MinVersion=10.0
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\AppiumSetupManager.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Appium Setup Manager"; Filename: "{app}\AppiumSetupManager.exe"
Name: "{autodesktop}\Appium Setup Manager"; Filename: "{app}\AppiumSetupManager.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\AppiumSetupManager.exe"; Description: "{cm:LaunchProgram,Appium Setup Manager}"; Flags: nowait postinstall skipifsilent
