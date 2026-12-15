<#
.SYNOPSIS
  ZEN36 dev commands in one place, so people and Claude run one short line instead of rebuilding long ones.

.EXAMPLE
  .\tools\zen.ps1 check                         # what this PC can run (tools, NuGet/npm reachable)
  .\tools\zen.ps1 build                         # build the .NET solution, errors/warnings only
  .\tools\zen.ps1 test                          # model-vs-SQL check + unit + architecture tests (no Docker)
  .\tools\zen.ps1 test-all                      # + integration tests (needs Docker)
  .\tools\zen.ps1 migration Ledger AddPhone     # model changed? writes db/postgres/migrations/ledger/NNN_add_phone.sql
  .\tools\zen.ps1 model-sql Ledger              # print the full schema EF expects (to compare/help write SQL)
  .\tools\zen.ps1 migrate                       # apply pending SQL migrations to the configured database, then exit
  .\tools\zen.ps1 run                           # run the API on http://localhost:5080 (applies migrations in Development)
  .\tools\zen.ps1 front                         # frontend: install if needed, typecheck, lint, build (needs npm)
#>
param(
    [Parameter(Position = 0)][ValidateSet('check', 'build', 'test', 'test-all', 'migration', 'model-sql', 'migrate', 'run', 'front')]
    [string]$Command = 'check',
    [Parameter(Position = 1)][string]$Module,
    [Parameter(Position = 2)][string]$Name
)

# Continue, not Stop: Windows PowerShell turns native tools' stderr progress text into errors. Exit codes are checked explicitly.
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $root 'backends/dotnet'
$sln = Join-Path $dotnet 'Zen36.slnx'
$host_ = Join-Path $dotnet 'src/Zen36.Host'

function Get-ModuleProject([string]$m) {
    if (-not $m) { throw 'Give the module name, e.g. Ledger' }
    $p = Join-Path $dotnet "src/Modules/Zen36.Modules.$m"
    if (-not (Test-Path $p)) { throw "Module project not found: $p" }
    return $p
}

# Schema name = the SchemaName constant in the module's DbContext.
function Get-ModuleSchema([string]$proj) {
    $line = Select-String -Path (Join-Path $proj 'Infrastructure/*DbContext.cs') -Pattern 'SchemaName = "([a-z0-9_]+)"' | Select-Object -First 1
    if (-not $line) { throw "No SchemaName constant found in $proj/Infrastructure/*DbContext.cs" }
    return $line.Matches[0].Groups[1].Value
}

# EF snapshots live in Infrastructure/EfModelHistory. They are a diff engine only, never run against a database.
function Get-LastEfMigration([string]$proj) {
    Get-ChildItem (Join-Path $proj 'Infrastructure/EfModelHistory') -Filter '*.cs' |
        Where-Object { $_.Name -match '^\d{14}_\w+\.cs$' } | Sort-Object Name | Select-Object -Last 1 |
        ForEach-Object { $_.BaseName }
}

function Test-Url([string]$url) {
    try { $null = Invoke-WebRequest $url -Method Head -UseBasicParsing -TimeoutSec 8; 'yes' } catch { 'no' }
}

switch ($Command) {
    'check' {
        $tools = 'dotnet', 'node', 'pnpm', 'npm', 'java', 'mvn', 'docker', 'psql'
        foreach ($t in $tools) {
            $c = Get-Command $t -ErrorAction SilentlyContinue
            '{0,-7} {1}' -f $t, $(if ($c) { 'yes' } else { 'no' })
        }
        if (Get-Command dotnet -ErrorAction SilentlyContinue) {
            # The SDK this repo needs comes from global.json, so upgrades don't touch this script.
            $want = (Get-Content (Join-Path $dotnet 'global.json') -Raw | ConvertFrom-Json).sdk.version.Split('.')[0]
            ".NET $want SDK: " + $(if (dotnet --list-sdks | Select-String "^$want\.") { 'yes' } else { "no (install SDK $want)" })
        }
        'NuGet reachable: ' + (Test-Url 'https://api.nuget.org/v3/index.json')
        'npm reachable:   ' + (Test-Url 'https://registry.npmjs.org/next')
        'Docker Hub:      ' + (Test-Url 'https://registry-1.docker.io/v2/')
    }
    'build' {
        dotnet build $sln -nologo -v q 2>&1 | Select-String -Pattern 'error|warn|Build succeeded|Time Elapsed' |
            ForEach-Object { $_.Line.Replace("$dotnet\", '') } | Sort-Object -Unique
    }
    'test' {
        Push-Location $dotnet
        try {
            # 1) Every model change must have its SQL migration (otherwise the database and the code drift apart).
            dotnet tool restore | Out-Null
            $drift = $false
            foreach ($proj in Get-ChildItem (Join-Path $dotnet 'src/Modules') -Directory) {
                if (-not (Test-Path (Join-Path $proj.FullName 'Infrastructure/EfModelHistory'))) { continue }
                $null = dotnet ef migrations has-pending-model-changes --project $proj.FullName --startup-project $proj.FullName 2>&1
                if ($LASTEXITCODE -ne 0) {
                    $drift = $true
                    $m = $proj.Name.Replace('Zen36.Modules.', '')
                    "MODEL CHANGED without SQL: $m -> run .\tools\zen.ps1 migration $m <WhatChanged>"
                }
            }
            if (-not $drift) { 'Model vs SQL migrations: in sync' }

            # 2) xunit v3 runs on Microsoft.Testing.Platform, switched on by backends/dotnet/global.json (so run from
            #    there). Exit code 8 = a project ran zero tests (integration filtered out): fine.
            dotnet test --solution $sln --filter-not-trait 'Category=Integration' --ignore-exit-code 8 2>&1 |
                Select-String -Pattern 'summary|error|failed|total:|succeeded:|skipped:' | ForEach-Object { $_.Line }
            if ($drift) { exit 1 }
        }
        finally { Pop-Location }
    }
    'test-all' {
        Push-Location $dotnet
        try { dotnet test --solution $sln 2>&1 | Select-String -Pattern 'summary|error|failed|total:|succeeded:|skipped:' | ForEach-Object { $_.Line } }
        finally { Pop-Location }
    }
    'migration' {
        # Change the C# model first, then run this. EF works out the difference; the result is written as the next
        # plain SQL file, which both backends run. Review it (renames show as drop+add!) and add data fixes if needed.
        if ($Name -notmatch '^[A-Z][A-Za-z0-9]+$') { throw 'Give a PascalCase name for the change, e.g. AddAccountPhone' }
        $proj = Get-ModuleProject $Module
        $schema = Get-ModuleSchema $proj
        $dir = Join-Path $root "db/postgres/migrations/$schema"
        New-Item -ItemType Directory -Force $dir | Out-Null
        $last = Get-ChildItem $dir -Filter '*.sql' | Sort-Object Name | Select-Object -Last 1
        $next = '{0:D3}' -f $(if ($last) { [int]$last.Name.Substring(0, 3) + 1 } else { 1 })
        $snake = ($Name -creplace '(?<!^)([A-Z])', '_$1').ToLower()
        $file = Join-Path $dir "${next}_$snake.sql"

        Push-Location $dotnet
        try {
            dotnet tool restore | Out-Null
            $prev = Get-LastEfMigration $proj
            if (-not $prev) { $prev = '0' }  # new module: diff from an empty model, so the first file creates everything
            dotnet ef migrations add $Name --project $proj --startup-project $proj --output-dir Infrastructure/EfModelHistory 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'dotnet ef migrations add failed (does the module build?)' }

            $tmp = New-TemporaryFile
            dotnet ef migrations script $prev $Name --no-transactions --project $proj --startup-project $proj -o $tmp.FullName 2>&1 | Out-Null
            # Keep only real schema statements: drop EF's own history-table bookkeeping.
            $blocks = (Get-Content $tmp.FullName -Raw) -split '(?:\r?\n){2,}' |
                Where-Object { $_.Trim() -and $_ -notmatch '__EFMigrationsHistory' }
            Remove-Item $tmp.FullName

            if (-not $blocks) {
                dotnet ef migrations remove --project $proj --startup-project $proj --force 2>&1 | Out-Null
                'No schema change found in the model. Nothing written.'
                return
            }

            $header = "-- $Name ($schema). Generated from the EF model on $(Get-Date -Format yyyy-MM-dd); reviewed by: <name>`n" +
                      "-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).`n"
            # UTF-8 without BOM, \n line endings (the checksum normalises them anyway).
            [IO.File]::WriteAllText($file, ($header + "`n" + ($blocks -join "`n`n").Trim() + "`n").Replace("`r`n", "`n"), (New-Object Text.UTF8Encoding $false))
            "Written: $file"
            'Next: review it, then .\tools\zen.ps1 build and .\tools\zen.ps1 test. The app applies it on startup / migrate.'
        }
        finally { Pop-Location }
    }
    'model-sql' {
        $proj = Get-ModuleProject $Module
        Push-Location $dotnet
        try { dotnet tool restore | Out-Null; dotnet ef dbcontext script --project $proj --startup-project $proj 2>&1 | Where-Object { $_ -notmatch '^Build (started|succeeded)' } }
        finally { Pop-Location }
    }
    'migrate' { dotnet run --project $host_ --launch-profile http -- migrate }
    'run' { dotnet run --project $host_ --launch-profile http }
    'front' {
        Push-Location (Join-Path $root 'frontend')
        try {
            if (-not (Test-Path node_modules)) { corepack enable; pnpm install }
            pnpm typecheck; pnpm lint; pnpm build
        }
        finally { Pop-Location }
    }
}
