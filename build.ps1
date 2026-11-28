# Gera o executavel unico e o zip que vai para o GitHub Releases.
#
#   .\build.ps1              -> dist\TraduzPrint-<versao>-win-x64.zip
#   .\build.ps1 -Instalar    -> tambem copia para %LOCALAPPDATA%\Programs\TraduzPrint
#
param(
    [switch]$Instalar
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $MyInvocation.MyCommand.Path
$projeto = Join-Path $raiz 'TraduzPrint.csproj'
$dist = Join-Path $raiz 'dist'

# a versao vem do .csproj: um lugar so' para mudar
$versao = (Select-String -Path $projeto -Pattern '<Version>([^<]+)</Version>').Matches[0].Groups[1].Value
if (-not $versao) { throw 'nao achei <Version> no .csproj' }

$dotnet = if (Test-Path "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe") {
    "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
} else {
    'dotnet'
}

Write-Host "publicando $versao..."
& $dotnet publish $projeto -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -o $dist

if ($LASTEXITCODE -ne 0) { throw "falhou o publish ($LASTEXITCODE)" }

Remove-Item (Join-Path $dist 'TraduzPrint.pdb') -ErrorAction SilentlyContinue

$zip = Join-Path $dist "TraduzPrint-$versao-win-x64.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path (Join-Path $dist 'TraduzPrint.exe') -DestinationPath $zip -CompressionLevel Optimal

$tamanho = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "pronto: $zip ($tamanho MB)"

if ($Instalar) {
    $alvo = Join-Path $env:LOCALAPPDATA 'Programs\TraduzPrint'
    New-Item -ItemType Directory -Force -Path $alvo | Out-Null
    Copy-Item (Join-Path $dist 'TraduzPrint.exe') $alvo -Force
    Write-Host "instalado em $alvo"
}
