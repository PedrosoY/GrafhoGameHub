# Publica uma versão nova do hub no GitHub Releases.
# Uso:  .\publicar.ps1 1.0.1
# Precisa: segredos.json nesta pasta, vpk (dotnet tool install -g vpk) e gh logado.
param([Parameter(Mandatory = $true)][string]$Versao)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not (Test-Path "segredos.json")) { throw "Falta o segredos.json (veja segredos.exemplo.json)." }

$gh = "gh"
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { $gh = "C:\Program Files\GitHub CLI\gh.exe" }
$token = & $gh auth token
$repo = "https://github.com/PedrosoY/GrafhoGameHub"

Remove-Item publish, Releases -Recurse -Force -ErrorAction SilentlyContinue

dotnet publish GrafhoGameHub.csproj -c Release -r win-x64 --self-contained -p:Version=$Versao -o publish
if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet publish" }

# Baixa a versão anterior para gerar atualização menor (delta).
vpk download github --repoUrl $repo --token $token -o Releases
vpk pack -u GrafhoHub -v $Versao -p publish -e GrafhoGameHub.exe --packTitle "GRAFHO Game Hub" --framework webview2 -o Releases
if ($LASTEXITCODE -ne 0) { throw "Falha no vpk pack" }

vpk upload github --repoUrl $repo --token $token -o Releases --publish --releaseName "GRAFHO Game Hub $Versao" --tag "v$Versao"
if ($LASTEXITCODE -ne 0) { throw "Falha no upload" }

Write-Host "Versão $Versao publicada. As máquinas atualizam ao abrir o hub."
