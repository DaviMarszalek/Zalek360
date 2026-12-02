# Funções compartilhadas pelos scripts da apresentação. Não execute direto: é carregado por subir/resetar/parar.
# Atua SOMENTE no projeto Docker zalek360-apresentacao (portas 3300/5300/55433). Nunca toca em zalek360 nem zalek360-revisao.

$script:Projeto = 'zalek360-apresentacao'
$script:Raiz = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script:ArquivoEnv = Join-Path $script:Raiz '.env.apresentacao'
$script:ModeloEnv = Join-Path $script:Raiz '.env.apresentacao.example'
$script:UrlSite = 'http://localhost:3300'
$script:UrlApi = 'http://127.0.0.1:5300'

function Write-Etapa([string]$Texto) { Write-Host ''; Write-Host "==> $Texto" -ForegroundColor Cyan }

function Test-DockerAtivo {
    # No PowerShell 5.1, stderr redirecionado vira erro com ErrorActionPreference=Stop; aqui vale só o código de saída.
    $anterior = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { docker info --format '{{.ServerVersion}}' 2>&1 | Out-Null; return ($LASTEXITCODE -eq 0) }
    catch { return $false }
    finally { $ErrorActionPreference = $anterior }
}

function Confirm-Docker {
    Write-Etapa 'Conferindo o Docker Desktop'
    if (Test-DockerAtivo) { Write-Host 'Docker Engine ativo.'; return }
    $exe = Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'
    if (Test-Path $exe) {
        Write-Host 'Docker parado. Abrindo o Docker Desktop (pode levar 1 a 2 minutos)...'
        Start-Process $exe | Out-Null
    } else {
        Write-Host 'Abra o Docker Desktop manualmente e espere aparecer "Engine running".' -ForegroundColor Yellow
    }
    $limite = (Get-Date).AddMinutes(4)
    while ((Get-Date) -lt $limite) {
        Start-Sleep -Seconds 5
        if (Test-DockerAtivo) { Write-Host 'Docker Engine ativo.'; return }
    }
    throw 'O Docker Desktop não ficou pronto. Abra-o, espere "Engine running" e rode o script de novo.'
}

function New-SegredoAleatorio([int]$Bytes) {
    $dados = New-Object byte[] $Bytes
    $gerador = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $gerador.GetBytes($dados) } finally { $gerador.Dispose() }
    return ([Convert]::ToBase64String($dados) -replace '[+/=]', '')
}

function Initialize-EnvApresentacao {
    if (Test-Path $script:ArquivoEnv) { return }
    Write-Etapa 'Criando .env.apresentacao (segredos aleatórios, só deste ambiente; não são exibidos)'
    $linhas = Get-Content $script:ModeloEnv -Encoding UTF8 | ForEach-Object {
        if ($_ -match '^POSTGRES_PASSWORD=') { "POSTGRES_PASSWORD=$(New-SegredoAleatorio 24)" }
        elseif ($_ -match '^JWT_CHAVE=') { "JWT_CHAVE=$(New-SegredoAleatorio 48)" }
        else { $_ }
    }
    [System.IO.File]::WriteAllLines($script:ArquivoEnv, [string[]]$linhas, (New-Object System.Text.UTF8Encoding $false))
}

function Invoke-Compose {
    # Função simples (sem param) para que "-d", "-v" etc. sigam direto para o docker compose.
    $argumentos = $args
    $anterior = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    Push-Location $script:Raiz
    try {
        & docker compose -p $script:Projeto --env-file $script:ArquivoEnv @argumentos
        $codigo = $LASTEXITCODE
    } finally { Pop-Location; $ErrorActionPreference = $anterior }
    if ($codigo -ne 0) { throw "docker compose $($argumentos -join ' ') falhou (código $codigo)." }
}

function Wait-Url([string]$Url, [string]$Nome, [int]$Minutos = 4) {
    $limite = (Get-Date).AddMinutes($Minutos)
    while ((Get-Date) -lt $limite) {
        try {
            $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5
            if ($r.StatusCode -eq 200) { Write-Host "$Nome respondendo ($Url)."; return }
        } catch { }
        Start-Sleep -Seconds 2
    }
    throw "$Nome não respondeu em $Url. Veja os logs: docker compose -p $script:Projeto logs --tail 80"
}

function Invoke-PrepararDados {
    Write-Etapa 'Preparando os dados de demonstração (pela API, como Administrador)'
    Push-Location $script:Raiz
    try {
        $env:ZALEK_API = $script:UrlApi
        & node (Join-Path $PSScriptRoot 'preparar-dados.mjs')
        if ($LASTEXITCODE -ne 0) { throw 'A preparação dos dados falhou (veja a mensagem acima).' }
    } finally { Pop-Location }
}

function Show-Enderecos {
    Write-Host ''
    Write-Host '==================== ZALEK360 - APRESENTAÇÃO ====================' -ForegroundColor Green
    Write-Host "  Sistema:  $script:UrlSite"
    Write-Host "  API:      $script:UrlApi/health"
    Write-Host '  Gestor:   gestao@zalekpersonalizados.com.br   senha Zalek@2026'
    Write-Host '  Admin:    admin@zalekpersonalizados.com.br    senha Zalek@2026'
    Write-Host '  Roteiro:  docs/apresentacao/ROTEIRO.md   Cola: docs/apresentacao/COLA.md'
    Write-Host '  Recomeçar do zero: powershell -ExecutionPolicy Bypass -File scripts\apresentacao\resetar.ps1'
    Write-Host '=================================================================' -ForegroundColor Green
}
