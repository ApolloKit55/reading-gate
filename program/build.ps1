# Builds the Reading Gate with the C# compiler that comes with Windows, so there's nothing to download. How it's built is in build.rsp.
#   .\build.ps1                      makes ReadingGate.exe, next to this script
#   .\build.ps1 -Out C:\some\x.exe   makes it there instead
# The program doesn't need this: it's one file, and it works without anything else in this folder.
param([string]$Out = (Join-Path $PSScriptRoot 'ReadingGate.exe'))
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'; $csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "Can't find the C# compiler that comes with Windows ($csc)." }
if (-not (Test-Path -LiteralPath (Join-Path $fw 'WPF\PresentationFramework.dll'))) { throw "Can't find the part of Windows the window is drawn with ($fw\WPF)." }
$eap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
Push-Location -LiteralPath $PSScriptRoot
try { $said = & $csc /nologo "/lib:$(Join-Path $fw 'WPF')" "/out:$Out" '@build.rsp' 2>&1; $code = $LASTEXITCODE } finally { Pop-Location; $ErrorActionPreference = $eap }
if ($code -ne 0) { $said | Select-Object -First 12 | ForEach-Object { Write-Host "     $_" }; throw 'The program did not compile.' }
