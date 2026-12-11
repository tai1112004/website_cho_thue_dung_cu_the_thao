param(
    [Parameter(Mandatory = $true)]
    [string]$BackupFolder,
    [string]$ContainerName = "sports_equipment_sqlserver",
    [string]$DatabaseName = "SportsEquipmentBorrowingDb"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $BackupFolder)) {
    throw "Không tìm thấy thư mục backup: $BackupFolder"
}

# Load SA_PASSWORD from .env
$envFile = Join-Path $PSScriptRoot "..\.env"
$saPassword = ""
if (Test-Path $envFile) {
    Get-Content $envFile | ForEach-Object {
        if ($_ -match "^SA_PASSWORD=(.+)$") {
            $saPassword = $matches[1].Trim()
        }
    }
}

if ([string]::IsNullOrWhiteSpace($saPassword)) {
    throw "Không tìm thấy SA_PASSWORD trong file .env"
}

$bakFile = Join-Path $BackupFolder "$DatabaseName.bak"
if (-not (Test-Path $bakFile)) {
    throw "Không tìm thấy file $bakFile"
}

Write-Host "1. Đang phục hồi cơ sở dữ liệu $DatabaseName..." -ForegroundColor Cyan
docker exec $ContainerName mkdir -p /var/opt/mssql/backup
docker cp "$bakFile" "${ContainerName}:/var/opt/mssql/backup/$DatabaseName.bak"

$sql = @"
IF DB_ID('$DatabaseName') IS NOT NULL
    ALTER DATABASE [$DatabaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [$DatabaseName]
    FROM DISK = N'/var/opt/mssql/backup/$DatabaseName.bak'
    WITH REPLACE;
ALTER DATABASE [$DatabaseName] SET MULTI_USER;
"@

docker exec $ContainerName /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$saPassword" -C -Q "$sql"

$uploadsZip = Join-Path $BackupFolder "uploads.zip"
if (Test-Path $uploadsZip) {
    Write-Host "2. Đang phục hồi thư mục ảnh upload..." -ForegroundColor Cyan
    $uploadsDir = Join-Path $PSScriptRoot "..\SportsEquipmentBorrowing\wwwroot\uploads"
    New-Item -ItemType Directory -Force -Path $uploadsDir | Out-Null
    Expand-Archive -Path $uploadsZip -DestinationPath $uploadsDir -Force
}

Write-Host "Phục hồi hoàn tất!" -ForegroundColor Green
