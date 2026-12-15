param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System','System.Core','System.Xaml','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem','System.Windows.Forms','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') | ForEach-Object {"/r:$fx\$_.dll"}
$flags=@('/nologo','/optimize+','/codepage:65001','/resource:src\Main.xaml,Main.xaml')
$out=Join-Path $PSScriptRoot 'out'
[IO.Directory]::CreateDirectory($out) | Out-Null
if ($Test) {
    [IO.Directory]::CreateDirectory((Join-Path $out 'tests')) | Out-Null
    & "$fx\csc.exe" @flags @refs /t:exe /main:Spire.Checks /out:out\tests\Checks.exe src\*.cs tests\Checks.cs
    if ($LASTEXITCODE) {throw '尖塔万象 · 测试程序编译失败'}
    Push-Location -LiteralPath $out
    try {
        & .\tests\Checks.exe
        if ($LASTEXITCODE) {throw '尖塔万象 · 测试未通过'}
    } finally { Pop-Location }
} else {
    if(!(Test-Path -LiteralPath 'src\App.ico')) { & "$PSScriptRoot\src\AppIcon.ps1" -Destination "$PSScriptRoot\src\App.ico" }
    $stage=Join-Path $out 'SpireManager.exe'
    $target=Join-Path $PSScriptRoot 'SpireManager.exe'
    $previous=Join-Path $out 'SpireManager.previous.bak'
    & "$fx\csc.exe" @flags @refs /win32icon:src\App.ico /t:winexe "/out:$stage" src\*.cs
    if ($LASTEXITCODE) {throw '尖塔万象 · 主程序编译失败'}
    if (Test-Path -LiteralPath $target) {
        [IO.File]::Replace($stage,$target,$previous)
    } else {
        [IO.File]::Move($stage,$target)
    }
    $binary = Get-Item -LiteralPath "$PSScriptRoot\SpireManager.exe"
    Write-Host "尖塔万象 · Spire Atlas $($binary.VersionInfo.ProductVersion)  $($binary.FullName)"
}
