# Gera o instalador (Setup.exe) e o zip portátil do Screen Chat em .\releases
#   .\build.ps1 -Version 1.0.1
# Requer: SDK do .NET 10 e "dotnet tool install -g vpk" (mesma versão do pacote Velopack)
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [string]$Output = 'releases'
)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

function Assert-Success { if ($LASTEXITCODE -ne 0) { throw "Falhou com código $LASTEXITCODE" } }

dotnet test ScreenChat.sln -c Release -v q -nologo
Assert-Success

$publish = Join-Path $PSScriptRoot 'publish'
if (Test-Path -LiteralPath $publish) { Remove-Item -LiteralPath $publish -Recurse -Force }

dotnet publish src\ScreenChat\ScreenChat.csproj -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:DebugType=none -o $publish -nologo -v q
Assert-Success

vpk pack --packId ScreenChat --packTitle 'Screen Chat' --packAuthors 'romulando' `
    --packVersion $Version --packDir $publish --mainExe ScreenChat.exe `
    --icon src\ScreenChat\Assets\icon.ico --runtime win-x64 --outputDir $Output
Assert-Success

Get-ChildItem -LiteralPath $Output | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
