# Bouwt dist\TreinSnake.exe met de C#-compiler die standaard in Windows zit.
$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe niet gevonden (.NET Framework 4 ontbreekt).' }

$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$out = Join-Path $dist 'TreinSnake.exe'
$src = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }

& $csc /nologo /codepage:65001 /target:winexe /optimize+ "/out:$out" /r:System.Windows.Forms.dll /r:System.Drawing.dll "/resource:$(Join-Path $PSScriptRoot 'assets\ns-logo.png'),TreinSnake.ns-logo.png" $src
if ($LASTEXITCODE -ne 0) { throw "Bouwen mislukt (exitcode $LASTEXITCODE)." }

Write-Host "Klaar: $out"
