# Publica uma versão nova do hub no GitHub Releases.
# Uso:  .\publicar.ps1 1.2.0
# Gera UM arquivo só (GrafhoGameHub.exe): dois cliques e abre, sem instalar e sem admin.
# As máquinas baixam a versão nova sozinhas (versao.txt + GrafhoGameHub.exe do último release).
# Precisa: segredos.json nesta pasta e gh logado.
param([Parameter(Mandatory = $true)][string]$Versao)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not (Test-Path "segredos.json")) { throw "Falta o segredos.json (veja segredos.exemplo.json)." }

$gh = "gh"
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { $gh = "C:\Program Files\GitHub CLI\gh.exe" }

Remove-Item publish -Recurse -Force -ErrorAction SilentlyContinue

dotnet publish GrafhoGameHub.csproj -c Release -p:PublishSingleFile=true -p:Version=$Versao -o publish
if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet publish" }

$exe = "publish\GrafhoGameHub.exe"
if (-not (Test-Path $exe)) { throw "Não achei $exe" }

# versao.txt: versão + SHA-256 (o hub confere o arquivo antes de trocar)
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
Set-Content -Path "publish\versao.txt" -Value "$Versao`n$hash" -NoNewline -Encoding ascii

& $gh release create "v$Versao" $exe "publish\versao.txt" --repo PedrosoY/GrafhoGameHub --title "GRAFHO Game Hub $Versao" --notes "Baixe o GrafhoGameHub.exe e dê dois cliques (não precisa instalar). As máquinas que já têm o hub se atualizam sozinhas." --latest
if ($LASTEXITCODE -ne 0) { throw "Falha ao criar o release" }

Write-Host "Versão $Versao publicada: publish\GrafhoGameHub.exe ($([math]::Round((Get-Item $exe).Length / 1MB)) MB)"
