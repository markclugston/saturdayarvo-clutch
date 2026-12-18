<#
.SYNOPSIS
    Checks that testdata/seed-data.sql runs on a new, fully migrated database.

.DESCRIPTION
    Creates a temporary database, applies all EF Core migrations, runs a copy of the
    seed script against it, then drops the database. Exit code 0 means the script ran.

    The seed script starts with USE [Clutch]. The copy is retargeted to the temporary
    database, and the check stops if that cannot be done safely.

.PARAMETER Server
    SQL Server instance, using Windows authentication. Needs rights to create databases.

.EXAMPLE
    .\.specify\tools\test-seed-data.ps1
#>
[CmdletBinding()]
param(
    [string]$Server = 'localhost',
    [string]$Root
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Not a parameter default: under "powershell -File", $PSScriptRoot is empty there.
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }

$seedFile = Join-Path $Root 'testdata/seed-data.sql'
$database = 'ClutchSeedTest_' + [guid]::NewGuid().ToString('N')
$copy = Join-Path ([IO.Path]::GetTempPath()) "$database.sql"

function Invoke-Sql([string[]]$Arguments) {
    & sqlcmd -S $Server -E -b @Arguments
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed with exit code $LASTEXITCODE." }
}

# Every USE must be the one line that gets retargeted, or the copy could write elsewhere.
$sql = Get-Content -LiteralPath $seedFile -Raw
$uses = [regex]::Matches($sql, '(?im)^[ \t]*USE[ \t]+[^\r\n]*')
if ($uses.Count -ne 1 -or $uses[0].Value.Trim() -ne 'USE [Clutch]') {
    throw "Expected exactly one 'USE [Clutch]' line in $seedFile. Nothing was run."
}
$sql = $sql.Remove($uses[0].Index, $uses[0].Length).Insert($uses[0].Index, "USE [$database]")

$created = $false
try {
    Invoke-Sql '-Q', "CREATE DATABASE [$database]"
    $created = $true

    & dotnet ef database update --project (Join-Path $Root 'src/Clutch.API') `
        --connection "Server=$Server;Database=$database;Integrated Security=True;TrustServerCertificate=True"
    if ($LASTEXITCODE -ne 0) { throw 'Applying the migrations failed.' }

    Set-Content -LiteralPath $copy -Value $sql -Encoding Unicode
    # Row counts are noise; errors are kept.
    Invoke-Sql '-i', $copy | Where-Object { $_ -notmatch 'rows affected|^\s*$' }

    Write-Host 'PASS: seed-data.sql ran on a new migrated database.'
}
finally {
    # The copy holds the same private data as the original.
    if (Test-Path -LiteralPath $copy) { Remove-Item -LiteralPath $copy -Force }
    if ($created) {
        Invoke-Sql '-Q', "ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]"
    }
}
