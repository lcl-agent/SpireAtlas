param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System','System.Core','System.Xaml','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem','System.Windows.Forms','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') | ForEach-Object {"/r:$fx\$_.dll"}
$flags=@('/nologo','/optimize+','/codepage:65001','/resource:src\Main.xaml,Main.xaml')
if ($Test) {
    & "$fx\csc.exe" @flags @refs /t:exe /main:Spire.Checks /out:tests\Checks.exe src\*.cs tests\Checks.cs
    if ($LASTEXITCODE) {throw '尖塔万象 · 测试程序编译失败'}
    & .\tests\Checks.exe
    if ($LASTEXITCODE) {throw '尖塔万象 · 测试未通过'}
} else {
    if(!(Test-Path -LiteralPath 'src\App.ico')) { & "$PSScriptRoot\src\AppIcon.ps1" -Destination "$PSScriptRoot\src\App.ico" }
    & "$fx\csc.exe" @flags @refs /win32icon:src\App.ico /t:winexe /out:SpireManager.exe src\*.cs
    if ($LASTEXITCODE) {throw '尖塔万象 · 主程序编译失败'}
    $binary = Get-Item -LiteralPath "$PSScriptRoot\SpireManager.exe"
    Write-Host "尖塔万象 · Spire Atlas $($binary.VersionInfo.ProductVersion)  $($binary.FullName)"
}
