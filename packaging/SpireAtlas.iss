#define Product "尖塔万象"
#define AppExe "SpireManager.exe"

[Setup]
AppId=SpireAtlas.lcl-agent
AppName={#Product}
AppVersion={#ReleaseVersion}
AppPublisher=lcl-agent
AppPublisherURL=https://github.com/lcl-agent/SpireWardrobe
AppSupportURL=https://github.com/lcl-agent/SpireWardrobe/issues
AppUpdatesURL=https://github.com/lcl-agent/SpireWardrobe/releases
VersionInfoVersion={#ReleaseVersion}.0
VersionInfoDescription=尖塔万象 · 杀戮尖塔 2 模组管理器安装程序
VersionInfoProductName={#Product}
DefaultDirName={localappdata}\Programs\SpireAtlas
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
DisableDirPage=auto
DisableWelcomePage=no
WizardStyle=modern
SetupIconFile=..\src\App.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#Product} {#ReleaseVersion}
AppMutex=Local\SpireModManager6
CloseApplications=no
RestartApplications=no
OutputDir=..\out\release
OutputBaseFilename=SpireAtlas-{#ReleaseVersion}-Setup
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "zhcn"; MessagesFile: "..\out\tools\ChineseSimplified.isl"

[Messages]
WelcomeLabel1=安装尖塔万象
WelcomeLabel2=杀戮尖塔 2 · Windows 模组管理器%n%n统一管理本地与创意工坊模组，切换预设、检查依赖、调整加载顺序。%n%n安装仅面向当前用户。安装和卸载都不会改动游戏、存档或已有的模组配置。
FinishedHeadingLabel=尖塔万象已安装
FinishedLabel=可以从开始菜单打开尖塔万象。首次使用时，程序会尝试从 Steam 库查找游戏。
SetupAppRunningError=尖塔万象正在运行。请先处理待应用的更改并关闭管理器，再点“确定”继续安装。
UninstallAppRunningError=请先关闭尖塔万象，再点“确定”继续卸载。

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; Flags: unchecked

[Files]
Source: "..\{#AppExe}"; DestDir: "{app}"

[Icons]
Name: "{userprograms}\{#Product}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{userdesktop}\{#Product}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "启动尖塔万象"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup: Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('请先通过 Windows 更新安装 .NET Framework 4.8 或更高的 4.x 版本，然后重新运行安装程序。', mbError, MB_OK, IDOK);
end;
