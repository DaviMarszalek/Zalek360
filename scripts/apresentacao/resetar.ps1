<#
.SYNOPSIS
  Recomeça a apresentação do zero: apaga SÓ o projeto zalek360-apresentacao (containers e volumes dele),
  sobe de novo com o seed e prepara os dados de demonstração.
.DESCRIPTION
  Usa "docker compose -p zalek360-apresentacao ... down -v". O nome do projeto é fixo neste script:
  o ambiente principal (zalek360) e o de revisão (zalek360-revisao) não são afetados.
  Por padrão não reconstrói as imagens (mais rápido); use -Build para reconstruir.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\apresentacao\resetar.ps1
#>
param([switch]$Build)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')

Confirm-Docker
Initialize-EnvApresentacao

Write-Etapa "Apagando o ambiente $script:Projeto (containers e volumes SÓ deste projeto)"
Invoke-Compose down -v --remove-orphans

if ($Build) { & (Join-Path $PSScriptRoot 'subir.ps1') } else { & (Join-Path $PSScriptRoot 'subir.ps1') -SemBuild }
