# Orientation CLI. Windows PowerShell 5.1 and later. No modules and no other tools.
$ErrorActionPreference = 'Stop'

$RepoRoot = $PSScriptRoot
if ([string]::IsNullOrEmpty($RepoRoot)) {
    $RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
}

function Read-TextLines {
    param([string]$Path)
    if (-not [System.IO.File]::Exists($Path)) {
        throw "Missing file: $Path"
    }
    $text = [System.IO.File]::ReadAllText($Path)
    if ($text.Length -gt 0 -and [int][char]$text[0] -eq 0xFEFF) {
        $text = $text.Substring(1)
    }
    $text = $text.Replace("`r`n", "`n").Replace("`r", "`n")
    if ($text.EndsWith("`n")) {
        $text = $text.Substring(0, $text.Length - 1)
    }
    $lines = New-Object System.Collections.Generic.List[string]
    if ($text.Length -eq 0) {
        return ,$lines
    }
    foreach ($line in $text.Split("`n")) {
        $lines.Add($line)
    }
    return ,$lines
}

function Format-JsonString {
    param([string]$Text)
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.Append('"')
    foreach ($ch in $Text.ToCharArray()) {
        $code = [int][char]$ch
        if ($ch -eq '"') {
            [void]$sb.Append('\"')
        }
        elseif ($ch -eq '\') {
            [void]$sb.Append('\\')
        }
        elseif ($ch -eq "`b") {
            [void]$sb.Append('\b')
        }
        elseif ($ch -eq "`f") {
            [void]$sb.Append('\f')
        }
        elseif ($ch -eq "`n") {
            [void]$sb.Append('\n')
        }
        elseif ($ch -eq "`r") {
            [void]$sb.Append('\r')
        }
        elseif ($ch -eq "`t") {
            [void]$sb.Append('\t')
        }
        elseif ($code -lt 32) {
            [void]$sb.Append('\u')
            [void]$sb.Append($code.ToString('x4'))
        }
        else {
            [void]$sb.Append($ch)
        }
    }
    [void]$sb.Append('"')
    return $sb.ToString()
}

function Format-JsonValue {
    param($Value, [int]$Indent)
    if ($null -eq $Value) {
        return 'null'
    }
    if ($Value -is [string]) {
        return (Format-JsonString $Value)
    }

    $dict = $Value -as [System.Collections.IDictionary]
    if ($null -ne $dict) {
        $sb = New-Object System.Text.StringBuilder
        [void]$sb.AppendLine('{')
        $keys = @($dict.Keys)
        for ($i = 0; $i -lt $keys.Count; $i++) {
            $key = [string]$keys[$i]
            $rendered = Format-JsonValue $dict[$key] ($Indent + 1)
            $comma = ''
            if ($i -lt ($keys.Count - 1)) {
                $comma = ','
            }
            [void]$sb.Append(('  ' * ($Indent + 1)))
            [void]$sb.Append((Format-JsonString $key))
            [void]$sb.Append(': ')
            [void]$sb.Append($rendered)
            [void]$sb.AppendLine($comma)
        }
        [void]$sb.Append(('  ' * $Indent))
        [void]$sb.Append('}')
        return $sb.ToString()
    }

    $list = $Value -as [System.Collections.IList]
    if ($null -ne $list) {
        if ($list.Count -eq 0) {
            return '[]'
        }
        $sb = New-Object System.Text.StringBuilder
        [void]$sb.AppendLine('[')
        for ($i = 0; $i -lt $list.Count; $i++) {
            $rendered = Format-JsonValue $list[$i] ($Indent + 1)
            $comma = ''
            if ($i -lt ($list.Count - 1)) {
                $comma = ','
            }
            [void]$sb.Append(('  ' * ($Indent + 1)))
            [void]$sb.Append($rendered)
            [void]$sb.AppendLine($comma)
        }
        [void]$sb.Append(('  ' * $Indent))
        [void]$sb.Append(']')
        return $sb.ToString()
    }

    throw 'Unsupported JSON value.'
}

function Show-Help {
    $help = @'
agent-cli.ps1

No-dependency orientation CLI. Reads this repo. Resolves paths from the script directory.

Usage:
  .\agent-cli.ps1 --help
  .\agent-cli.ps1 status [--json]
  .\agent-cli.ps1 handoff [--json]
  .\agent-cli.ps1 schema [--json]

Subcommands:
  status
      Print the four lines in .ai/STATUS.md.
      --json writes a JSON array of those lines.
  handoff
      Print the lines in .ai/HANDOFF.md.
      --json writes a JSON array of those lines.
  schema
      Print the job table names and the app catalog table names from SCHEMA.md.
      --json writes an object with jobTables and appCatalogTables.
'@
    Write-Output $help
}

function Write-LinesOrJson {
    param($Lines, [bool]$AsJson)
    if ($AsJson) {
        Write-Output (Format-JsonValue $Lines 0)
        return
    }
    foreach ($line in $Lines) {
        Write-Output $line
    }
}

function Get-SchemaTables {
    param([string]$Path)
    $lines = Read-TextLines $Path
    $section = 'job'
    $job = New-Object System.Collections.Generic.List[string]
    $catalog = New-Object System.Collections.Generic.List[string]
    foreach ($line in $lines) {
        $trimmed = $line.Trim()
        if ($trimmed -eq '# App catalog') {
            $section = 'catalog'
            continue
        }
        if ($trimmed.StartsWith('## ')) {
            $name = $trimmed.Substring(3).Trim()
            if ($name.Length -eq 0) {
                continue
            }
            if ($section -eq 'catalog') {
                $catalog.Add($name)
            }
            else {
                $job.Add($name)
            }
        }
    }
    $tables = New-Object System.Collections.Specialized.OrderedDictionary
    $tables['jobTables'] = $job
    $tables['appCatalogTables'] = $catalog
    return ,$tables
}

$command = $null
$asJson = $false
foreach ($arg in $args) {
    if ($arg -eq '--help' -or $arg -eq '-h' -or $arg -eq '-?' -or $arg -eq '/?' -or $arg -eq 'help') {
        Show-Help
        return
    }
    if ($arg -eq '--json') {
        $asJson = $true
        continue
    }
    if ($arg.StartsWith('-')) {
        [Console]::Error.WriteLine("Unknown option: $arg")
        Show-Help
        return
    }
    if ($null -ne $command) {
        [Console]::Error.WriteLine("Unexpected argument: $arg")
        Show-Help
        return
    }
    $command = $arg
}

if ([string]::IsNullOrEmpty($command)) {
    Show-Help
    return
}

switch ($command.ToLowerInvariant()) {
    'status' {
        $path = Join-Path $RepoRoot '.ai\STATUS.md'
        Write-LinesOrJson (Read-TextLines $path) $asJson
    }
    'handoff' {
        $path = Join-Path $RepoRoot '.ai\HANDOFF.md'
        Write-LinesOrJson (Read-TextLines $path) $asJson
    }
    'schema' {
        $path = Join-Path $RepoRoot 'SCHEMA.md'
        $tables = Get-SchemaTables $path
        if ($asJson) {
            Write-Output (Format-JsonValue $tables 0)
        }
        else {
            Write-Output 'jobTables:'
            foreach ($name in $tables['jobTables']) {
                Write-Output $name
            }
            Write-Output ''
            Write-Output 'appCatalogTables:'
            foreach ($name in $tables['appCatalogTables']) {
                Write-Output $name
            }
        }
    }
    default {
        [Console]::Error.WriteLine("Unknown subcommand: $command")
        Show-Help
    }
}
