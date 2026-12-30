<#
 Starts a local SQL Server 2022 container for ATLAS and writes the connection string to
 %AppData%\ATLAS\appsettings.Local.json (outside the repository, never committed).
 The SA password is generated randomly on first run.
#>
$ErrorActionPreference = 'Stop'
$name = 'atlas-sql'
$cfgDir = Join-Path $env:APPDATA 'ATLAS'
$cfg = Join-Path $cfgDir 'appsettings.Local.json'

docker version | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Docker is not running. Start Docker Desktop and try again.' }

$existing = docker ps -a --filter "name=^$name$" --format '{{.Names}}'
if ($existing -eq $name) {
    if (-not (Test-Path $cfg)) { throw "Container '$name' exists but $cfg is missing. Run: docker rm -f $name ; docker volume rm atlas-sql-data  (this deletes the database) and start again." }
    docker start $name | Out-Null
    Write-Host "Container '$name' started."
} else {
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 18; $rng.GetBytes($bytes)
    $password = 'Aa1!' + ([Convert]::ToBase64String($bytes) -replace '[^A-Za-z0-9]', 'x')
    docker run -d --name $name -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=$password" -p 1433:1433 -v atlas-sql-data:/var/opt/mssql mcr.microsoft.com/mssql/server:2022-latest | Out-Null
    New-Item -ItemType Directory -Force $cfgDir | Out-Null
    $cs = "Server=localhost,1433;Database=ATLAS;User Id=sa;Password=$password;TrustServerCertificate=True;Encrypt=False"
    @{ ConnectionStrings = @{ Atlas = $cs } } | ConvertTo-Json | Set-Content -Path $cfg -Encoding UTF8
    Write-Host "Container '$name' created. Connection string saved to $cfg"
}

$pw = ((Get-Content $cfg -Raw | ConvertFrom-Json).ConnectionStrings.Atlas -split 'Password=')[1] -split ';' | Select-Object -First 1
Write-Host 'Waiting for SQL Server to accept connections...'
$ErrorActionPreference = 'Continue'   # sqlcmd writes to stderr while the server is still starting; that is expected
for ($i = 0; $i -lt 60; $i++) {
    $null = docker exec $name /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P $pw -Q 'SELECT 1' 2>&1
    if ($LASTEXITCODE -eq 0) { Write-Host 'SQL Server is ready.'; exit 0 }
    Start-Sleep -Seconds 3
}
$ErrorActionPreference = 'Stop'
throw 'SQL Server did not become ready in time. Check: docker logs atlas-sql'
