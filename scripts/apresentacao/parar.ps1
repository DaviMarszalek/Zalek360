<#
.SYNOPSIS
  Para o ambiente de apresentação (zalek360-apresentacao) mantendo os dados.
  Para apagar tudo e recomeçar, use resetar.ps1.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\apresentacao\parar.ps1
#>
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')

if (-not (Test-DockerAtivo)) { Write-Host 'Docker não está ativo; nada a parar.'; return }
if (-not (Test-Path $script:ArquivoEnv)) { Write-Host '.env.apresentacao não existe; o ambiente nunca foi criado.'; return }
Write-Etapa "Parando $script:Projeto (os dados ficam guardados)"
Invoke-Compose down
Write-Host 'Ambiente de apresentação parado. Para subir de novo: scripts\apresentacao\subir.ps1 -SemBuild'
