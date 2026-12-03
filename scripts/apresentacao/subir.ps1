<#
.SYNOPSIS
  Sobe o ambiente de apresentação (projeto Docker zalek360-apresentacao) e prepara os dados de demonstração.
.DESCRIPTION
  1. Confere o Docker Desktop (abre-o se estiver parado).
  2. Cria .env.apresentacao na primeira vez (segredos aleatórios, nunca exibidos).
  3. docker compose -p zalek360-apresentacao --env-file .env.apresentacao up --build -d --wait
  4. Espera a API (/health) e o site responderem.
  5. Prepara os dados (idempotente) e mostra endereços e logins.
  Não toca nos projetos zalek360 (principal) nem zalek360-revisao.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\apresentacao\subir.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\apresentacao\subir.ps1 -SemBuild   # mais rápido, usa as imagens já construídas
#>
param([switch]$SemBuild)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')

Confirm-Docker
Initialize-EnvApresentacao

if ($SemBuild) {
    Write-Etapa 'Subindo os containers (sem reconstruir as imagens)'
    Invoke-Compose up -d --wait
} else {
    Write-Etapa 'Construindo e subindo os containers (a primeira vez leva alguns minutos)'
    Invoke-Compose up --build -d --wait
}

Write-Etapa 'Esperando a API e o site'
Wait-Url "$script:UrlApi/health" 'API'
Wait-Url "$script:UrlSite/login" 'Site'

Invoke-PrepararDados
Show-Enderecos
