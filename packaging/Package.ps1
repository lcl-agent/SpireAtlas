# Run with PowerShell 7 after build.ps1. No signing certificate is bundled.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path -Parent $PSScriptRoot
$exe = Get-Item -LiteralPath (Join-Path $root 'SpireManager.exe')
$version = $exe.VersionInfo.FileVersion
if ($version -notmatch '^(\d+\.\d+\.\d+)\.0$') { throw "Unexpected version $version" }
$version = $Matches[1]
$out = Join-Path $root 'out/release'
$tools = Join-Path $root 'out/tools'
New-Item -ItemType Directory -Force -Path $out,$tools | Out-Null
$setup = Join-Path $out "SpireAtlas-$version-Setup.exe"
$portable = Join-Path $out "SpireAtlas-$version-Portable.zip"
$compiler = Join-Path $tools 'Inno/ISCC.exe'
$language = Join-Path $tools 'ChineseSimplified.isl'

# Only a disposable CI runner installs the compiler. On a workstation, use the developer's existing Inno Setup.
if ($env:GITHUB_ACTIONS -ne 'true') {
    $compiler = (Get-Command ISCC.exe -ErrorAction Stop).Source
}
if (!(Test-Path -LiteralPath $compiler)) {
    $download = Join-Path $tools 'innosetup-6.7.3.exe'
    Invoke-WebRequest 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_3/innosetup-6.7.3.exe' -OutFile $download -MaximumRetryCount 3
    if ((Get-FileHash $download).Hash -ne '9c73c3bae7ed48d44112a0f48e66742c00090bdb5bef71d9d3c056c66e97b732') { throw 'Unexpected Inno Setup hash' }
    $install = Start-Process -FilePath $download -ArgumentList @('/CURRENTUSER','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/NOICONS','/NOFILEASSOC',('/DIR="' + (Split-Path -Parent $compiler) + '"')) -WindowStyle Hidden -Wait -PassThru
    if ($install.ExitCode -ne 0) { throw "Inno Setup install failed $($install.ExitCode)" }
}
if (!(Test-Path -LiteralPath $language)) {
    Invoke-WebRequest 'https://raw.githubusercontent.com/jrsoftware/issrc/is-6_7_3/Files/Languages/Unofficial/ChineseSimplified.isl' -OutFile $language -MaximumRetryCount 3
}
if ((git hash-object --no-filters -- $language) -ne 'd6a11c4490de07dad443ade668289fc954dfa1ed') { throw 'Translation hash mismatch' }
& $compiler /Qp "/DReleaseVersion=$version" (Join-Path $PSScriptRoot 'SpireAtlas.iss')
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $setup)) { throw 'Installer build failed' }
Compress-Archive -LiteralPath $exe.FullName -DestinationPath $portable -Force
$lines = foreach ($file in $setup,$portable) {
    (Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant() + '  ' + (Split-Path -Leaf $file)
}
$lines | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
$lines
if ($env:GITHUB_OUTPUT) { "version=$version" >> $env:GITHUB_OUTPUT }
