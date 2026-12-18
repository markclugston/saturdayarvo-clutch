<#
.SYNOPSIS
    Saves images pasted into the current Claude Code conversation to disk.

.DESCRIPTION
    A pasted image reaches the agent as pixels, not as a file, so the agent cannot
    copy it. Claude Code records it in the session transcript
    (~/.claude/projects/<project>/<session>.jsonl) as a base64 image block. This
    script writes each image the user pasted (not screenshots returned by tools)
    to the destination folder, skipping duplicates, and prints each path written.

    The transcript is the most recently written one for the current folder,
    which is the running session. Claude Code only: other agents keep no such
    transcript.

.PARAMETER Destination
    Folder to write the images to. Created if missing.

.PARAMETER Prefix
    File name prefix. Files are named <Prefix>-01.png, <Prefix>-02.jpg, ...

.PARAMETER Transcript
    Transcript file to read. Defaults to the current session's.

.EXAMPLE
    .\.specify\tools\save-pasted-images.ps1 -Destination specs/064-budget-view/references
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Destination,
    [string]$Prefix = 'pasted',
    [string]$Transcript
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $Transcript) {
    $configDir = if ($env:CLAUDE_CONFIG_DIR) { $env:CLAUDE_CONFIG_DIR } else { Join-Path $HOME '.claude' }
    $projectName = (Get-Location).ProviderPath -replace '[^A-Za-z0-9]', '-'
    $projectDir = Join-Path (Join-Path $configDir 'projects') $projectName
    if (-not (Test-Path $projectDir)) { throw "No Claude Code transcripts for this folder: $projectDir" }
    $latest = Get-ChildItem $projectDir -Filter *.jsonl | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latest) { throw "No Claude Code transcript in $projectDir" }
    $Transcript = $latest.FullName
}

# ConvertFrom-Json in Windows PowerShell 5.1 rejects lines over 2 MB, which large screenshots exceed.
Add-Type -AssemblyName System.Web.Extensions
$json = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength = [int]::MaxValue

$extensions = @{ 'image/png' = 'png'; 'image/jpeg' = 'jpg'; 'image/gif' = 'gif'; 'image/webp' = 'webp' }
$sha = [System.Security.Cryptography.SHA256]::Create()
$seen = @{}
$count = 0

foreach ($line in [System.IO.File]::ReadLines($Transcript)) {
    if (-not $line.Contains('"type":"image"') -or -not $line.Contains('"type":"user"')) { continue }
    $entry = $json.DeserializeObject($line)
    if ($entry['type'] -ne 'user' -or $entry['isSidechain'] -eq $true) { continue }
    $content = $entry['message']['content']
    if ($content -is [string]) { continue }

    # Only top-level image blocks are pasted by the user; tool results nest theirs.
    foreach ($block in $content) {
        if ($block['type'] -ne 'image' -or $block['source']['type'] -ne 'base64') { continue }
        $bytes = [Convert]::FromBase64String($block['source']['data'])
        $hash = [BitConverter]::ToString($sha.ComputeHash($bytes))
        if ($seen.ContainsKey($hash)) { continue }
        $seen[$hash] = $true

        $count++
        $ext = $extensions[$block['source']['media_type']]
        if (-not $ext) { $ext = 'png' }
        if ($count -eq 1) { New-Item -ItemType Directory -Force -Path $Destination | Out-Null }
        $path = Join-Path $Destination ('{0}-{1:D2}.{2}' -f $Prefix, $count, $ext)
        [System.IO.File]::WriteAllBytes((Join-Path (Resolve-Path $Destination) (Split-Path $path -Leaf)), $bytes)
        Write-Output $path
    }
}

if ($count -eq 0) { Write-Output "No pasted images in $Transcript" }
