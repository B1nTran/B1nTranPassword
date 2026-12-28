$ErrorActionPreference = "Stop"

$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fwDir "csc.exe"
$wpfDir = Join-Path $fwDir "WPF"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$icoPath = Join-Path $root "assets\app.ico"
$appExe = Join-Path $root "B1n Password.exe"
$setupExe = Join-Path $root "B1n Password Setup.exe"

if (-not (Test-Path $icoPath)) {
    & powershell -ExecutionPolicy Bypass -File (Join-Path $root "tools\MakeIcon.ps1")
}

# 1. Build B1n Password.exe
& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /utf8output `
    /win32icon:"$icoPath" `
    /out:"$appExe" `
    /r:"$wpfDir\PresentationFramework.dll" `
    /r:"$wpfDir\PresentationCore.dll" `
    /r:"$wpfDir\WindowsBase.dll" `
    /r:"$fwDir\System.Xaml.dll" `
    /r:"$fwDir\System.Drawing.dll" `
    /r:"$fwDir\System.Runtime.Serialization.dll" `
    /r:"$fwDir\System.Security.dll" `
    /r:"$fwDir\System.Web.Extensions.dll" `
    (Join-Path $root "src\VaultCrypto.cs") `
    (Join-Path $root "src\TotpHelper.cs") `
    (Join-Path $root "src\GistSyncHelper.cs") `
    (Join-Path $root "src\App.cs")

if ($LASTEXITCODE -ne 0) {
    throw "App compile failed with exit code $LASTEXITCODE"
}
Write-Host "Built app:   $appExe" -ForegroundColor Green

# 2. Package B1n Password.exe inside B1n Password Setup.exe
& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /utf8output `
    /win32icon:"$icoPath" `
    /resource:"$appExe,B1nPassword.exe" `
    /out:"$setupExe" `
    /r:"$wpfDir\PresentationFramework.dll" `
    /r:"$wpfDir\PresentationCore.dll" `
    /r:"$wpfDir\WindowsBase.dll" `
    /r:"$fwDir\System.Xaml.dll" `
    /r:"$fwDir\System.Drawing.dll" `
    /r:"$fwDir\System.Windows.Forms.dll" `
    (Join-Path $root "src\Setup.cs")

if ($LASTEXITCODE -ne 0) {
    throw "Setup compile failed with exit code $LASTEXITCODE"
}
Write-Host "Built setup: $setupExe ($((Get-Item $setupExe).Length) bytes)" -ForegroundColor Cyan
