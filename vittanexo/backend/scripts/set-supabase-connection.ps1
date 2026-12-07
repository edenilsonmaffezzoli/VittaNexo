<#
  Aponta o backend do VittaNexo para o banco do Supabase.

  - Pede a senha do banco sem exibi-la e sem gravá-la em arquivo do repositório.
  - Testa a conexão antes de salvar.
  - Guarda a connection string no user-secrets do projeto VittaNexo.Api (perfil do usuário do Windows).
  - Mantém a conexão local anterior em ConnectionStrings:LocalConnection, para voltar se precisar.

  Uso (na pasta vittanexo/backend):
    powershell -ExecutionPolicy Bypass -File scripts\set-supabase-connection.ps1

  A senha é a "Database password" do projeto: Supabase > Project Settings > Database.
#>
param(
  [string]$ProjectRef = 'pnxftrrpsroedyfwleau',
  # Pooler de sessão (IPv4). A conexão direta db.<ref>.supabase.co é só IPv6.
  [string]$PoolerHost = 'aws-1-us-west-2.pooler.supabase.com',
  [int]$Port = 5432,
  [string]$Database = 'postgres'
)

$ErrorActionPreference = 'Stop'
$apiProject = Join-Path $PSScriptRoot '..\VittaNexo.Api'
$psql = 'C:\Program Files\PostgreSQL\17\bin\psql.exe'
$user = "postgres.$ProjectRef"

$secure = Read-Host "Senha do banco do Supabase (projeto $ProjectRef)" -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
  $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
} finally {
  [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}
if ([string]::IsNullOrWhiteSpace($password)) { throw 'Senha vazia.' }
if ($password -match ';') { throw 'A senha contém ";". Troque a senha no Supabase por uma sem ";" ou ajuste a connection string manualmente.' }

Write-Host "Testando conexão com $PoolerHost..."
if (Test-Path $psql) {
  $env:PGPASSWORD = $password; $env:PGSSLMODE = 'require'; $env:PGCONNECT_TIMEOUT = '10'
  try {
    $result = & $psql -w -h $PoolerHost -p $Port -U $user -d $Database -t -A -c 'select version();' 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Falha na conexão: $result" }
    Write-Host "Conectado: $($result | Select-Object -First 1)"
  } finally {
    Remove-Item Env:\PGPASSWORD, Env:\PGSSLMODE, Env:\PGCONNECT_TIMEOUT -ErrorAction SilentlyContinue
  }
} else {
  Write-Host 'psql não encontrado; a conexão será testada quando a API subir.'
}

Push-Location $apiProject
try {
  $current = dotnet user-secrets list 2>$null | Where-Object { $_ -match '^ConnectionStrings:DefaultConnection = ' }
  $currentValue = if ($current) { ($current -replace '^ConnectionStrings:DefaultConnection = ', '').Trim() } else { '' }
  $hasLocal = dotnet user-secrets list 2>$null | Where-Object { $_ -match '^ConnectionStrings:LocalConnection = ' }
  if ($currentValue -match 'Host=localhost' -and -not $hasLocal) {
    dotnet user-secrets set 'ConnectionStrings:LocalConnection' $currentValue | Out-Null
    Write-Host 'Conexão local anterior guardada em ConnectionStrings:LocalConnection.'
  }

  $cs = "Host=$PoolerHost;Port=$Port;Database=$Database;Username=$user;Password=$password;SSL Mode=Require;Timeout=15;Command Timeout=60"
  dotnet user-secrets set 'ConnectionStrings:DefaultConnection' $cs | Out-Null
  Write-Host 'ConnectionStrings:DefaultConnection agora aponta para o Supabase.'
} finally {
  Pop-Location
  $password = $null
}

Write-Host ''
Write-Host 'Pronto. Na próxima vez que a API subir, ela cria o schema "vittanexo" e as tabelas no Supabase.'
