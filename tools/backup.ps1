<#
Backs up one ZEN36 client: the PostgreSQL database and the folders with uploaded files.

  .\tools\backup.ps1 -Database zen36 -To D:\zen36-backups -Files "D:\zen36\files" -Keep 30

Makes <To>\<Database>_<yyyyMMdd_HHmmss>\ with database.dump, files_1.zip ... and checksums.txt, and removes this script's own
backups of that database older than -Keep days (never the newest one). The password comes from PGPASSWORD or pgpass.conf, never from the command line.
Run it every night with Task Scheduler and copy the folder to another place.
#>
param(
    [Parameter(Mandatory)][string]$Database,
    [Parameter(Mandatory)][string]$To,
    [string[]]$Files = @(),
    [string]$Server = 'localhost',
    [int]$Port = 5432,
    [string]$User = 'postgres',
    [ValidateRange(1, 3650)][int]$Keep = 30,
    [string]$PgBin = ''
)
$ErrorActionPreference = 'Stop'

function Find-PgTool([string]$name) {
    if ($PgBin) { return Join-Path $PgBin "$name.exe" }
    $found = Get-Command $name -ErrorAction SilentlyContinue
    if ($found) { return $found.Source }
    $dir = Get-ChildItem 'C:\Program Files\PostgreSQL' -Directory -ErrorAction SilentlyContinue | Sort-Object { [int]($_.Name -replace '\D', '0') } | Select-Object -Last 1
    if ($dir) { return Join-Path $dir.FullName "bin\$name.exe" }
    throw "$name not found: give the folder with -PgBin"
}

foreach ($f in $Files) { if (-not (Test-Path -LiteralPath $f)) { throw "Folder with files not found: $f" } }
$name = "{0}_{1:yyyyMMdd_HHmmss}" -f $Database, (Get-Date)
$work = Join-Path $To "$name.part"   # renamed when complete, so a half backup is never taken for a whole one
New-Item -ItemType Directory -Force $work | Out-Null

& (Find-PgTool 'pg_dump') --host $Server --port $Port --username $User --no-password --format custom --file (Join-Path $work 'database.dump') $Database
if ($LASTEXITCODE -ne 0) { throw 'pg_dump failed: nothing was backed up' }
$i = 0
foreach ($f in $Files) {
    $i++
    if (Get-ChildItem -LiteralPath $f -Recurse -File | Select-Object -First 1) { Compress-Archive -Path (Join-Path $f '*') -DestinationPath (Join-Path $work "files_$i.zip") }
}
Get-ChildItem $work -File | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $_.Name } | Set-Content (Join-Path $work 'checksums.txt') -Encoding ascii
$done = Join-Path $To $name
Move-Item -LiteralPath $work -Destination $done

$pattern = '^' + [regex]::Escape($Database) + '_\d{8}_\d{6}$'
Get-ChildItem $To -Directory | Where-Object { $_.Name -match $pattern } | Sort-Object Name -Descending | Select-Object -Skip 1 |
    Where-Object { $_.CreationTime -lt (Get-Date).AddDays(-$Keep) } | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force; "Removed old backup: $($_.Name)" }
$size = [math]::Round((Get-ChildItem $done -File | Measure-Object Length -Sum).Sum / 1MB, 1)
"Backup complete: $done ($size MB)"
