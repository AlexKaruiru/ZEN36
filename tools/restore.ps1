<#
Restores a backup made by backup.ps1 into a NEW database, and checks it. It never overwrites: an existing database or a folder with files is refused.

  .\tools\restore.ps1 -From D:\zen36-backups\zen36_20270115_010000 -Database zen36_restored -FilesTo D:\zen36\files_restored
  .\tools\restore.ps1 -From D:\zen36-backups\zen36_20270115_010000 -Database zen36_trial -Trial     # check it, then drop the trial database again

Do a -Trial every quarter and write the result in docs/TEST_LOG.md.
#>
param(
    [Parameter(Mandatory)][string]$From,
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9_]{0,62}$')][string]$Database,
    [string]$FilesTo = '',
    [string]$Server = 'localhost',
    [int]$Port = 5432,
    [string]$User = 'postgres',
    [switch]$Trial,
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
$at = @('--host', $Server, '--port', $Port, '--username', $User, '--no-password')
$psql = Find-PgTool 'psql'
function Invoke-Sql([string]$db, [string]$sql) {
    $answer = & $psql @at --no-psqlrc --tuples-only --no-align --set ON_ERROR_STOP=1 --dbname $db --command $sql
    if ($LASTEXITCODE -ne 0) { throw "The database refused: $sql" }
    return $answer
}

# 1) The backup is whole.
foreach ($line in Get-Content (Join-Path $From 'checksums.txt')) {
    $hash, $file = $line -split '  ', 2
    if ((Get-FileHash (Join-Path $From $file) -Algorithm SHA256).Hash -ne $hash) { throw "$file is damaged: its checksum differs" }
}
'Checksums: correct'

# 2) Into a new database only.
if (Invoke-Sql 'postgres' "SELECT 1 FROM pg_database WHERE datname = '$Database'") { throw "Database $Database exists already: choose another name" }
if ($FilesTo -and (Test-Path -LiteralPath $FilesTo) -and (Get-ChildItem -LiteralPath $FilesTo -Force | Select-Object -First 1)) { throw "$FilesTo is not empty: choose another folder" }
$watch = [Diagnostics.Stopwatch]::StartNew()
& (Find-PgTool 'createdb') @at --template template0 --encoding UTF8 $Database
if ($LASTEXITCODE -ne 0) { throw 'createdb failed' }
try {
    & (Find-PgTool 'pg_restore') @at --dbname $Database --no-owner --exit-on-error --jobs 4 (Join-Path $From 'database.dump')
    if ($LASTEXITCODE -ne 0) { throw 'pg_restore failed' }

    # 3) The books are whole: debits equal credits in total and per journal.
    $open = Invoke-Sql $Database 'SELECT count(*) FROM (SELECT journal_entry_id FROM ledger.journal_lines GROUP BY journal_entry_id HAVING sum(debit) <> sum(credit)) x'
    if ([int]$open -ne 0) { throw "$open journals do not balance in the restored database" }
    $counts = Invoke-Sql $Database "SELECT (SELECT count(*) FROM ledger.journal_entries) || ' journals, ' || (SELECT count(*) FROM iam.users) || ' users, ' || (SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog','information_schema')) || ' tables'"
    "Restored in $([math]::Round($watch.Elapsed.TotalSeconds)) seconds: $counts; every journal balances"
    if ($FilesTo) {
        $i = 0
        foreach ($zip in Get-ChildItem $From -Filter 'files_*.zip' | Sort-Object Name) { $i++; Expand-Archive -LiteralPath $zip.FullName -DestinationPath (Join-Path $FilesTo $i) }
        "Files: $i folder(s) in $FilesTo"
    }
}
catch {
    & (Find-PgTool 'dropdb') @at $Database   # made by this run a moment ago
    throw
}
if ($Trial) {
    & (Find-PgTool 'dropdb') @at $Database
    'Trial database dropped again. The backup can be restored.'
}
