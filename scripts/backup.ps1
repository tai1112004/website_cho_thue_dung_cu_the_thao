param(
    [string]$ContainerName = "sports_equipment_sqlserver",
    [string]$DatabaseName = "SportsEquipmentBorrowingDb"
)

$ErrorActionPreference = "Stop"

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

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$backupDir = Join-Path $PSScriptRoot "..\backups\$timestamp"
New-Item -ItemType Directory -Force -Path $backupDir | Out-Null

Write-Host "1. Đang sao lưu cơ sở dữ liệu $DatabaseName..." -ForegroundColor Cyan
docker exec $ContainerName mkdir -p /var/opt/mssql/backup
$sql = "BACKUP DATABASE [$DatabaseName] TO DISK = N'/var/opt/mssql/backup/$DatabaseName.bak' WITH FORMAT, INIT, NAME = N'$DatabaseName-Full';"
docker exec $ContainerName /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$saPassword" -C -Q "$sql"

$bakOut = Join-Path $backupDir "$DatabaseName.bak"
docker cp "${ContainerName}:/var/opt/mssql/backup/$DatabaseName.bak" "$bakOut"

Write-Host "2. Đang sao lưu thư mục ảnh upload..." -ForegroundColor Cyan
$uploadsDir = Join-Path $PSScriptRoot "..\SportsEquipmentBorrowing\wwwroot\uploads"
$uploadsZip = Join-Path $backupDir "uploads.zip"
if (Test-Path $uploadsDir) {
    Compress-Archive -Path "$uploadsDir\*" -DestinationPath $uploadsZip -Force
}

Write-Host "Sao lưu hoàn tất tại: $backupDir" -ForegroundColor Green
Get-ChildItem $backupDir | Format-Table Name, Length
