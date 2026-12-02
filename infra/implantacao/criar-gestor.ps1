<#
.SYNOPSIS
  Cria uma conta Gestor no Zalek360 pela API (POST /api/usuarios), autenticando como Administrador.

.DESCRIPTION
  Enquanto a tela de Usuários não existe, este script é o caminho para criar a conta do dia a dia (Gestor).
  - Pede a senha do Administrador e a senha nova do Gestor (duas vezes) SEM ECO. Nenhuma senha é aceita
    por argumento de linha de comando, gravada em arquivo ou exibida.
  - Usa o token devolvido pelo login no cabeçalho Authorization (não depende do cookie, que pode exigir HTTPS).
  - Só aceita a API neste computador (127.0.0.1 ou localhost), como publicada pelo docker-compose.yml.
  - A política de senha é a da API: mínimo de 12 caracteres e até 72 bytes. Erros da API são mostrados como vieram.
  Execute com o ambiente em execução.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File infra/implantacao/criar-gestor.ps1 -Nome "Maria Gestora" -Email gestao@empresa.com.br

.EXAMPLE
  # Ambiente de revisão
  powershell -ExecutionPolicy Bypass -File infra/implantacao/criar-gestor.ps1 -Nome "Teste" -Email gestor@example.test -Api http://127.0.0.1:5100
#>
param(
    [string]$Nome,
    [string]$Email,
    [string]$EmailAdministrador = 'admin@zalekpersonalizados.com.br',
    [string]$Api = 'http://127.0.0.1:5000'
)
$ErrorActionPreference = 'Stop'

function ConvertFrom-SenhaSegura([System.Security.SecureString]$Segura) {
    $ponteiro = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Segura)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ponteiro) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ponteiro) }
}

function Invoke-ApiJson([string]$Metodo, [string]$Url, [hashtable]$Corpo, [hashtable]$Cabecalhos = @{}) {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($Corpo | ConvertTo-Json -Compress))
    try {
        return Invoke-RestMethod -Method $Metodo -Uri $Url -Body $bytes -ContentType 'application/json; charset=utf-8' -Headers $Cabecalhos -UseBasicParsing
    } catch {
        $mensagem = $_.Exception.Message
        $corpoErro = $null
        if ($_.ErrorDetails -and $_.ErrorDetails.Message) { $corpoErro = $_.ErrorDetails.Message }
        elseif ($_.Exception.Response) {
            try {
                $leitor = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream(), [System.Text.Encoding]::UTF8)
                $corpoErro = $leitor.ReadToEnd()
            } catch { }
        }
        if ($corpoErro) {
            try {
                $erro = $corpoErro | ConvertFrom-Json
                $mensagem = $erro.message
                if ($erro.errors) {
                    foreach ($campo in $erro.errors.PSObject.Properties) { $mensagem += "`n  - $($campo.Name): $($campo.Value -join ' ')" }
                }
            } catch { }
        }
        throw $mensagem
    }
}

function New-ContaGestor {
    param(
        [Parameter(Mandatory = $true)][string]$Nome,
        [Parameter(Mandatory = $true)][string]$Email,
        [Parameter(Mandatory = $true)][string]$EmailAdministrador,
        [Parameter(Mandatory = $true)][System.Security.SecureString]$SenhaAdministrador,
        [Parameter(Mandatory = $true)][System.Security.SecureString]$SenhaGestor,
        [Parameter(Mandatory = $true)][string]$Api
    )
    $uri = [Uri]$Api
    if ($uri.Host -notin @('127.0.0.1', 'localhost')) { throw "Use a API deste computador (127.0.0.1 ou localhost). Recebido: $($uri.Host)." }
    $base = $Api.TrimEnd('/')

    $login = Invoke-ApiJson 'Post' "$base/api/auth/login" @{
        email = $EmailAdministrador; senha = (ConvertFrom-SenhaSegura $SenhaAdministrador); manterConectado = $false
    }
    if ($login.usuario.perfil -ne 'Administrador') { throw 'A conta informada não é de Administrador. Nada foi criado.' }

    $criado = Invoke-ApiJson 'Post' "$base/api/usuarios" @{
        nome = $Nome; email = $Email; senha = (ConvertFrom-SenhaSegura $SenhaGestor)
    } @{ Authorization = "Bearer $($login.accessToken)" }
    return $criado
}

# Execução direta (o arquivo também pode ser carregado com ". arquivo" para testes, sem executar o trecho abaixo).
if ($MyInvocation.InvocationName -ne '.') {
    if (-not $Nome) { $Nome = Read-Host 'Nome do Gestor' }
    if (-not $Email) { $Email = Read-Host 'E-mail do Gestor' }
    $senhaAdmin = Read-Host "Senha atual do Administrador ($EmailAdministrador)" -AsSecureString
    $senha1 = Read-Host 'Senha nova do Gestor (mínimo de 12 caracteres)' -AsSecureString
    $senha2 = Read-Host 'Repita a senha nova do Gestor' -AsSecureString
    if ((ConvertFrom-SenhaSegura $senha1) -cne (ConvertFrom-SenhaSegura $senha2)) {
        Write-Error 'As duas digitações da senha do Gestor não conferem. Nada foi criado.'
        exit 4
    }
    try {
        $conta = New-ContaGestor -Nome $Nome -Email $Email -EmailAdministrador $EmailAdministrador -SenhaAdministrador $senhaAdmin -SenhaGestor $senha1 -Api $Api
        Write-Output "Conta Gestor criada: $($conta.nome) <$($conta.email)>. Entre no sistema com ela para o dia a dia."
        exit 0
    } catch {
        Write-Error "Não foi possível criar a conta: $($_.Exception.Message)"
        exit 1
    }
}
