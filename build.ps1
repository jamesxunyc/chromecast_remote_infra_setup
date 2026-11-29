$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$binDir = Join-Path $root 'bin'
if (-not (Test-Path $binDir)) {
    New-Item -ItemType Directory -Path $binDir | Out-Null
}

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fxDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wpfDir = Join-Path $fxDir 'WPF'
$winMd = 'C:\Windows\System32\WinMetadata'

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

Write-Host 'Compiling ChromecastRemoteIR.exe...' -ForegroundColor Cyan
$appSources = Get-ChildItem -Path (Join-Path $root 'src') -Filter '*.cs' -Recurse | ForEach-Object { $_.FullName }
$appOut = Join-Path $binDir 'ChromecastRemoteIR.exe'

$appArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$appOut",
    "/r:$fxDir\System.dll",
    "/r:$fxDir\System.Core.dll",
    "/r:$fxDir\System.Xaml.dll",
    "/r:$fxDir\System.Web.Extensions.dll",
    "/r:$fxDir\System.Runtime.dll",
    "/r:$fxDir\System.Threading.Tasks.dll",
    "/r:$fxDir\System.Runtime.InteropServices.WindowsRuntime.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$winMd\Windows.Devices.winmd",
    "/r:$winMd\Windows.Storage.winmd",
    "/r:$winMd\Windows.Foundation.winmd"
) + $appSources

& $csc @appArgs
if ($LASTEXITCODE -ne 0) {
    throw "ChromecastRemoteIR.exe build failed with exit code $LASTEXITCODE"
}
Write-Host "Built: $appOut" -ForegroundColor Green

Write-Host 'Compiling Tests.exe...' -ForegroundColor Cyan
$testOut = Join-Path $binDir 'Tests.exe'
$testSources = @(
    (Join-Path $root 'src\Protocol\IrCodeModel.cs'),
    (Join-Path $root 'src\Protocol\IrProtocolEncoder.cs'),
    (Join-Path $root 'src\Protocol\ProntoConverter.cs'),
    (Join-Path $root 'src\Protocol\FlipperIrParser.cs'),
    (Join-Path $root 'src\Database\IrDatabase.cs'),
    (Join-Path $root 'src\Storage\DeviceProfileStore.cs'),
    (Join-Path $root 'tests\ProtocolTests.cs')
)

$testArgs = @(
    '/nologo',
    '/target:exe',
    '/platform:x64',
    "/out:$testOut",
    "/r:$fxDir\System.dll",
    "/r:$fxDir\System.Core.dll",
    "/r:$fxDir\System.Web.Extensions.dll"
) + $testSources

& $csc @testArgs
if ($LASTEXITCODE -ne 0) {
    throw "Tests.exe build failed with exit code $LASTEXITCODE"
}
Write-Host "Built: $testOut" -ForegroundColor Green

Write-Host 'Running unit tests...' -ForegroundColor Cyan
& $testOut
if ($LASTEXITCODE -ne 0) {
    throw "Unit tests failed with exit code $LASTEXITCODE"
}
