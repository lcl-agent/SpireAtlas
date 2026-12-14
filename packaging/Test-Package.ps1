# Installation smoke tests run only on a disposable Windows runner.
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:SPIRE_RUNNER -ne 'github-hosted') { throw 'Hosted CI only' }
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'out/release'
$setup = Join-Path $out "SpireAtlas-$Version-Setup.exe"
$zip = Join-Path $out "SpireAtlas-$Version-Portable.zip"
$expected = (Get-FileHash -LiteralPath (Join-Path $root 'SpireManager.exe')).Hash
$work = Join-Path $env:RUNNER_TEMP ('Spire test ' + [guid]::NewGuid().ToString('N'))
$destination = Join-Path $work '尖塔万象'
$program = Join-Path $destination 'SpireManager.exe'
$uninstall = Join-Path $destination 'unins000.exe'
$startLink = Join-Path ([Environment]::GetFolderPath('Programs')) '尖塔万象.lnk'
$desktopLink = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) '尖塔万象.lnk'
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SpireAtlas.lcl-agent_is1'
$prefs = Join-Path $env:LOCALAPPDATA 'STS2-ModManager'
if ((Test-Path $reg) -or (Test-Path $startLink) -or (Test-Path $desktopLink) -or (Test-Path $prefs)) { throw 'Expected a clean runner' }
New-Item -ItemType Directory -Path $prefs | Out-Null
$marker = Join-Path $prefs 'library-v6.json'
'{"test":"preserve"}' | Set-Content -LiteralPath $marker
$before = (Get-FileHash -LiteralPath $marker).Hash
function Assert-Profile {
    if ((Get-FileHash -LiteralPath $marker).Hash -ne $before) { throw 'User data changed' }
}
function Invoke-Installer([string]$File, [string[]]$Options) {
    $arguments = @('/VERYSILENT','/SP-','/SUPPRESSMSGBOXES','/NORESTART') + $Options
    $p = Start-Process -FilePath $File -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($p.ExitCode -ne 0) { throw "Setup exit code $($p.ExitCode)" }
    Assert-Profile
}
function Assert-Installed {
    if ((Get-FileHash -LiteralPath $program).Hash -ne $expected) { throw 'Application binary mismatch' }
    if ((Get-ItemProperty -LiteralPath $reg).DisplayVersion -ne $Version) { throw 'Missing uninstall entry or wrong version' }
    if (!(Test-Path $startLink) -or !(Test-Path $uninstall)) { throw 'Missing Start menu link or uninstaller' }
    # Read Unicode paths through Windows Shell, including on non-Chinese systems.
    $shell = New-Object -ComObject Shell.Application
    foreach ($shortcut in $startLink,$desktopLink) {
        $folder = $shell.Namespace((Split-Path -Parent $shortcut))
        $item = $folder.ParseName((Split-Path -Leaf $shortcut))
        $target = $item.GetLink.Path
        Write-Host "Shell link: $shortcut -> $target"
        if ($target -ne $program) { throw "Expected $program, got $target" }
    }
}
$payload = Join-Path $work 'portable'
Expand-Archive -LiteralPath $zip -DestinationPath $payload
$files = @(Get-ChildItem -LiteralPath $payload -Force -Recurse)
if ($files.Count -ne 1 -or $files[0].Name -ne 'SpireManager.exe' -or (Get-FileHash $files[0].FullName).Hash -ne $expected) { throw 'Unexpected ZIP contents' }
Write-Host 'PASS Portable ZIP contains only the tested executable'
Invoke-Installer $setup @(('/DIR="' + $destination + '"'),'/TASKS=desktopicon')
Assert-Installed
if (!(Test-Path $desktopLink)) { throw 'Desktop shortcut missing' }
Write-Host 'PASS Fresh per-user install, shortcuts, registry, Chinese path and settings preserved'
Invoke-Installer $setup @()
Assert-Installed
Write-Host 'PASS Repeat install uses the previous directory'
# Start the installed application via the actual Start menu shortcut.
Start-Process -FilePath $startLink -WindowStyle Hidden
$deadline = [DateTime]::UtcNow.AddSeconds(25)
do {
    Start-Sleep -Milliseconds 400
    $app = Get-Process -Name SpireManager -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $program } | Select-Object -First 1
} until (($app -and $app.MainWindowHandle -ne 0) -or [DateTime]::UtcNow -gt $deadline)
if (!$app -or $app.MainWindowHandle -eq 0) { throw 'Installed window did not open' }
Write-Host "PASS Launched installed application: $($app.MainWindowTitle)"
if (!$app.CloseMainWindow() -or !$app.WaitForExit(15000)) { throw 'Application did not close normally' }
# The app itself saves its preferences on exit. The uninstaller must leave that exact file intact.
$before = (Get-FileHash -LiteralPath $marker).Hash
Invoke-Installer $uninstall @()
if ((Test-Path $program) -or (Test-Path $reg) -or (Test-Path $startLink) -or (Test-Path $desktopLink)) { throw 'Uninstall left application entries' }
Write-Host 'PASS Uninstall removes application and shortcuts but keeps settings'
