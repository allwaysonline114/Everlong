; 本地构建单个离线安装文件；不发布任何内容。
#define AppVersion "0.4.28"
#ifndef AppSource
  #define AppSource "..\dist\Everlong-0.4.28-win-x64"
#endif
#ifndef RuntimeSource
  #define RuntimeSource "..\.local\installer\MicrosoftEdgeWebView2Setup.exe"
#endif
#ifndef SetupOutput
  #define SetupOutput "..\dist"
#endif
[Setup]
AppId={{7B4E2A91-8C1F-4D63-A90E-4E86E5C1B204}
AppName=Everlong
AppVersion={#AppVersion}
VersionInfoVersion=0.4.28.0
AppPublisher=Everlong
DefaultDirName={localappdata}\Programs\Everlong
DefaultGroupName=Everlong
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#SetupOutput}
OutputBaseFilename=Everlong-{#AppVersion}-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Everlong.exe
SetupIconFile=..\assets\icons\everlong.ico
CloseApplications=yes
RestartApplications=no
[Languages]
#if FileExists("ChineseSimplified.isl")
Name: "chinesesimp"; MessagesFile: "ChineseSimplified.isl"
#else
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
#endif
[InstallDelete]
Type: files; Name: "{app}\Web\guide.html"
Type: files; Name: "{app}\Web\guide.js"
Type: files; Name: "{app}\Payloads\claude\linux-x64"
Type: files; Name: "{app}\Payloads\claude\linux-x64.json"
Type: files; Name: "{app}\licenses\Claude-Code.txt"
Type: dirifempty; Name: "{app}\Payloads\claude"
[Files]
Source: "{#AppSource}\*"; DestDir: "{app}"; Excludes: "\Payloads\claude\*,\Web\guide.html,\Web\guide.js,\licenses\Claude-Code.txt"; Flags: ignoreversion recursesubdirs createallsubdirs
#if FileExists(RuntimeSource)
Source: "{#RuntimeSource}"; DestDir: "{tmp}"; DestName: "WebView2-offline.exe"; Flags: deleteafterinstall
#endif
[Icons]
Name: "{userdesktop}\Everlong"; Filename: "{app}\Everlong.exe"; IconFilename: "{app}\Icons\everlong.ico"; IconIndex: 0
Name: "{userprograms}\Everlong"; Filename: "{app}\Everlong.exe"; IconFilename: "{app}\Icons\everlong.ico"; IconIndex: 0
[Run]
#if FileExists(RuntimeSource)
Filename: "{tmp}\WebView2-offline.exe"; Parameters: "/silent /install"; Flags: waituntilterminated; Check: NeedsWebView
#endif
Filename: "{app}\Everlong.exe"; Description: "启动 Everlong"; Flags: nowait postinstall skipifsilent
[Code]
function NeedsWebView: Boolean;
var Version: String;
begin
  Result := not ((RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')) or
    (RegQueryStringValue(HKLM32, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')) or
    (RegQueryStringValue(HKLM64, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')));
end;
