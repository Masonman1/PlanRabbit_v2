# Orientation CLI. Windows PowerShell 5.1 and later. No modules.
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
    if ($Value -is [bool]) {
        if ($Value) {
            return 'true'
        }
        return 'false'
    }
    if ($Value -is [int] -or $Value -is [long]) {
        return [System.Convert]::ToString([long]$Value, [System.Globalization.CultureInfo]::InvariantCulture)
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
  .\agent-cli.ps1 files [path...] [--owns path=text] [--concerns path=integer]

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
  files
      Refresh files.json from src/. Skip directories named bin or obj.
      A path argument, --owns, or --concerns names a file this packet created or changed.
      Named files are remeasured. --concerns sets concerns.
      Partial is filled from a partial class or x:Class match.
      The names are MainWindow, SlotTreeView, SheetView, AppCatalog, GeometryStore, JobStore, PageStore, and Ingest, in that order, joined by semicolons.
      Other files keep concerns and partial. Owns and job stay on a path that remains.
      A new path needs --owns and --concerns or the script stops.
      A dirty file that is not named keeps its current lines and size.
      Lines are counted with ReadAllLines. The summary is rebuilt.
      The file is UTF-8 with no BOM and LF line endings.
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

function Skip-JsonWhitespace {
    param($State)
    $text = $State.Text
    $i = [int]$State.Index
    $n = [int]$State.Length
    while ($i -lt $n) {
        $c = $text[$i]
        if ($c -ne ' ' -and $c -ne "`t" -and $c -ne "`n" -and $c -ne "`r") {
            break
        }
        $i++
    }
    $State.Index = $i
}

function Read-JsonLiteral {
    param($State, [string]$Word, $Result)
    $i = [int]$State.Index
    if (($i + $Word.Length) -gt [int]$State.Length) {
        throw 'Unexpected end of JSON.'
    }
    $slice = $State.Text.Substring($i, $Word.Length)
    if ($slice -cne $Word) {
        throw "Expected $Word."
    }
    $State.Index = $i + $Word.Length
    return ,$Result
}

function Read-JsonString {
    param($State)
    $text = $State.Text
    $i = [int]$State.Index
    if ($i -ge [int]$State.Length -or $text[$i] -ne '"') {
        throw 'Expected string.'
    }
    $i++
    $sb = New-Object System.Text.StringBuilder
    while ($i -lt [int]$State.Length) {
        $c = $text[$i]
        if ($c -eq '"') {
            $State.Index = $i + 1
            return $sb.ToString()
        }
        if ($c -eq '\') {
            $i++
            if ($i -ge [int]$State.Length) {
                throw 'Bad escape.'
            }
            $e = $text[$i]
            if ($e -eq '"') { [void]$sb.Append('"') }
            elseif ($e -eq '\') { [void]$sb.Append('\') }
            elseif ($e -eq '/') { [void]$sb.Append('/') }
            elseif ($e -eq 'b') { [void]$sb.Append("`b") }
            elseif ($e -eq 'f') { [void]$sb.Append("`f") }
            elseif ($e -eq 'n') { [void]$sb.Append("`n") }
            elseif ($e -eq 'r') { [void]$sb.Append("`r") }
            elseif ($e -eq 't') { [void]$sb.Append("`t") }
            elseif ($e -eq 'u') {
                if (($i + 4) -ge [int]$State.Length) {
                    throw 'Bad unicode escape.'
                }
                $hex = $text.Substring($i + 1, 4)
                $code = [Convert]::ToInt32($hex, 16)
                [void]$sb.Append([char]$code)
                $i += 4
            }
            else {
                throw "Bad escape $e."
            }
            $i++
            continue
        }
        if ([int]$c -lt 32) {
            throw 'Raw control character in JSON string.'
        }
        [void]$sb.Append($c)
        $i++
    }
    throw 'Unterminated string.'
}

function Read-JsonNumber {
    param($State)
    $text = $State.Text
    $i = [int]$State.Index
    $start = $i
    $n = [int]$State.Length
    if ($i -lt $n -and $text[$i] -eq '-') {
        $i++
    }
    if ($i -ge $n -or -not [char]::IsDigit($text[$i])) {
        throw 'Bad number.'
    }
    if ($text[$i] -eq '0') {
        $i++
    }
    else {
        while ($i -lt $n -and [char]::IsDigit($text[$i])) {
            $i++
        }
    }
    $float = $false
    if ($i -lt $n -and $text[$i] -eq '.') {
        $float = $true
        $i++
        if ($i -ge $n -or -not [char]::IsDigit($text[$i])) {
            throw 'Bad number.'
        }
        while ($i -lt $n -and [char]::IsDigit($text[$i])) {
            $i++
        }
    }
    if ($i -lt $n -and ($text[$i] -eq 'e' -or $text[$i] -eq 'E')) {
        $float = $true
        $i++
        if ($i -lt $n -and ($text[$i] -eq '+' -or $text[$i] -eq '-')) {
            $i++
        }
        if ($i -ge $n -or -not [char]::IsDigit($text[$i])) {
            throw 'Bad number.'
        }
        while ($i -lt $n -and [char]::IsDigit($text[$i])) {
            $i++
        }
    }
    $lexeme = $text.Substring($start, $i - $start)
    $State.Index = $i
    if ($float) {
        throw 'files.json numbers are integers.'
    }
    $parsed = [long]::Parse($lexeme, [System.Globalization.CultureInfo]::InvariantCulture)
    if ($parsed -le [int]::MaxValue -and $parsed -ge [int]::MinValue) {
        return [int]$parsed
    }
    return $parsed
}

function Read-JsonExpect {
    param($State, [char]$Expected)
    Skip-JsonWhitespace $State
    if ([int]$State.Index -ge [int]$State.Length -or $State.Text[[int]$State.Index] -ne $Expected) {
        throw "Expected $Expected at index $($State.Index)."
    }
    $State.Index = [int]$State.Index + 1
}

function Read-JsonValue {
    param($State)
    Skip-JsonWhitespace $State
    if ([int]$State.Index -ge [int]$State.Length) {
        throw 'Unexpected end of JSON.'
    }
    $c = $State.Text[[int]$State.Index]
    if ($c -eq '{') {
        $parsed = Read-JsonObject $State
        return ,$parsed
    }
    if ($c -eq '[') {
        $parsed = Read-JsonArray $State
        return ,$parsed
    }
    if ($c -eq '"') {
        return (Read-JsonString $State)
    }
    if ($c -eq 't') {
        return (Read-JsonLiteral $State 'true' $true)
    }
    if ($c -eq 'f') {
        return (Read-JsonLiteral $State 'false' $false)
    }
    if ($c -eq 'n') {
        return (Read-JsonLiteral $State 'null' $null)
    }
    if ($c -eq '-' -or [char]::IsDigit($c)) {
        return (Read-JsonNumber $State)
    }
    throw "Unexpected JSON character at index $($State.Index)."
}

function Read-JsonObject {
    param($State)
    if ($State.Text[[int]$State.Index] -ne '{') {
        throw 'Expected object.'
    }
    $State.Index = [int]$State.Index + 1
    $obj = New-Object System.Collections.Specialized.OrderedDictionary
    Skip-JsonWhitespace $State
    if ([int]$State.Index -lt [int]$State.Length -and $State.Text[[int]$State.Index] -eq '}') {
        $State.Index = [int]$State.Index + 1
        return ,$obj
    }
    while ($true) {
        Skip-JsonWhitespace $State
        $key = Read-JsonString $State
        Read-JsonExpect $State ':'
        $val = Read-JsonValue $State
        $obj[$key] = $val
        Skip-JsonWhitespace $State
        if ([int]$State.Index -ge [int]$State.Length) {
            throw 'Unterminated object.'
        }
        $c = $State.Text[[int]$State.Index]
        if ($c -eq ',') {
            $State.Index = [int]$State.Index + 1
            continue
        }
        if ($c -eq '}') {
            $State.Index = [int]$State.Index + 1
            return ,$obj
        }
        throw "Expected comma or end of object at index $($State.Index)."
    }
}

function Read-JsonArray {
    param($State)
    if ($State.Text[[int]$State.Index] -ne '[') {
        throw 'Expected array.'
    }
    $State.Index = [int]$State.Index + 1
    $list = New-Object System.Collections.Generic.List[object]
    Skip-JsonWhitespace $State
    if ([int]$State.Index -lt [int]$State.Length -and $State.Text[[int]$State.Index] -eq ']') {
        $State.Index = [int]$State.Index + 1
        return ,$list
    }
    while ($true) {
        $val = Read-JsonValue $State
        $list.Add($val)
        Skip-JsonWhitespace $State
        if ([int]$State.Index -ge [int]$State.Length) {
            throw 'Unterminated array.'
        }
        $c = $State.Text[[int]$State.Index]
        if ($c -eq ',') {
            $State.Index = [int]$State.Index + 1
            continue
        }
        if ($c -eq ']') {
            $State.Index = [int]$State.Index + 1
            return ,$list
        }
        throw "Expected comma or end of array at index $($State.Index)."
    }
}

function Read-JsonDocument {
    param([string]$Text)
    $state = @{
        Text = $Text
        Index = 0
        Length = $Text.Length
    }
    $value = Read-JsonValue $state
    Skip-JsonWhitespace $state
    if ([int]$state.Index -ne [int]$state.Length) {
        throw 'Trailing data in JSON.'
    }
    return ,$value
}

function ConvertTo-InventoryInt {
    param($Value, [string]$Label)
    if ($Value -is [int]) {
        return $Value
    }
    if ($Value -is [long]) {
        if ($Value -gt [int]::MaxValue -or $Value -lt [int]::MinValue) {
            return $Value
        }
        return [int]$Value
    }
    throw "$Label is not an integer."
}

function ConvertTo-FileRecord {
    param($Obj)
    if ($Obj -isnot [System.Collections.IDictionary]) {
        throw 'files.json files entry is not an object.'
    }
    foreach ($key in @('path', 'lines', 'size', 'owns', 'job', 'concerns', 'partial')) {
        if (-not $Obj.Contains($key)) {
            throw "files.json file object is missing $key."
        }
    }
    foreach ($key in @('path', 'owns', 'job', 'partial')) {
        if ($Obj[$key] -isnot [string]) {
            throw "$key is not a string."
        }
    }
    $rec = New-Object System.Collections.Specialized.OrderedDictionary
    $rec['path'] = ([string]$Obj['path']).Replace('\', '/')
    $rec['lines'] = ConvertTo-InventoryInt $Obj['lines'] 'lines'
    $rec['size'] = ConvertTo-InventoryInt $Obj['size'] 'size'
    $rec['owns'] = [string]$Obj['owns']
    $rec['job'] = [string]$Obj['job']
    $rec['concerns'] = ConvertTo-InventoryInt $Obj['concerns'] 'concerns'
    $rec['partial'] = [string]$Obj['partial']
    return ,$rec
}

function Read-FilesInventory {
    param([string]$Path)
    $byPath = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([StringComparer]::Ordinal)
    if (-not [System.IO.File]::Exists($Path)) {
        return ,$byPath
    }
    $text = [System.IO.File]::ReadAllText($Path)
    $root = Read-JsonDocument $text
    if ($root -isnot [System.Collections.IDictionary]) {
        throw 'files.json root is not an object.'
    }
    if (-not $root.Contains('files')) {
        throw 'files.json is missing files.'
    }
    $files = $root['files']
    if ($files -isnot [System.Collections.IList]) {
        throw 'files.json files is not an array.'
    }
    foreach ($item in $files) {
        $rec = ConvertTo-FileRecord $item
        $path = [string]$rec['path']
        if ($byPath.ContainsKey($path)) {
            throw "Duplicate path in files.json: $path"
        }
        $byPath[$path] = $rec
    }
    return ,$byPath
}

function ConvertTo-InventoryPath {
    param([string]$Raw)
    $text = $Raw.Trim()
    if ([string]::IsNullOrEmpty($text)) {
        throw 'Empty path.'
    }
    if (-not [System.IO.Path]::IsPathRooted($text)) {
        $combined = Join-Path $RepoRoot ($text.Replace('/', '\'))
        $full = [System.IO.Path]::GetFullPath($combined)
    }
    else {
        $full = [System.IO.Path]::GetFullPath($text)
    }
    $prefix = [System.IO.Path]::GetFullPath($RepoRoot).TrimEnd('\') + '\'
    if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Path is outside the repo: $Raw"
    }
    return $full.Substring($prefix.Length).Replace('\', '/')
}

function Get-FilesArguments {
    param([string[]]$FileArguments)
    if ($null -eq $FileArguments) {
        $FileArguments = @()
    }
    $named = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $owns = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
    $concerns = New-Object 'System.Collections.Generic.Dictionary[string,int]' ([StringComparer]::Ordinal)
    for ($i = 0; $i -lt $FileArguments.Count; $i++) {
        $arg = [string]$FileArguments[$i]
        if ($arg -eq '--owns' -or $arg -eq '--concerns') {
            if (($i + 1) -ge $FileArguments.Count) {
                throw "Missing value for $arg."
            }
            $i++
            $value = [string]$FileArguments[$i]
            $eq = $value.IndexOf('=')
            if ($eq -le 0) {
                throw "$arg requires path=value."
            }
            $path = ConvertTo-InventoryPath $value.Substring(0, $eq)
            $rest = $value.Substring($eq + 1)
            [void]$named.Add($path)
            if ($arg -eq '--owns') {
                $owns[$path] = $rest
            }
            else {
                if ($rest -notmatch '^\d+$') {
                    throw "concerns must be a non-negative integer: $value"
                }
                $concerns[$path] = [int]$rest
            }
            continue
        }
        if ($arg.StartsWith('-')) {
            throw "Unknown option: $arg"
        }
        [void]$named.Add((ConvertTo-InventoryPath $arg))
    }
    $result = [pscustomobject]@{
        Named = $named
        Owns = $owns
        Concerns = $concerns
    }
    return ,$result
}

function Get-SrcPaths {
    $list = New-Object System.Collections.Generic.List[string]
    $src = [System.IO.Path]::GetFullPath((Join-Path $RepoRoot 'src'))
    if (-not [System.IO.Directory]::Exists($src)) {
        return ,$list
    }
    $prefix = [System.IO.Path]::GetFullPath($RepoRoot).TrimEnd('\') + '\'
    $pending = New-Object System.Collections.Generic.Stack[string]
    $pending.Push($src)
    while ($pending.Count -gt 0) {
        $dir = $pending.Pop()
        foreach ($sub in [System.IO.Directory]::GetDirectories($dir)) {
            $name = [System.IO.Path]::GetFileName($sub)
            if ($name -ceq 'bin' -or $name -ceq 'obj') {
                continue
            }
            $pending.Push($sub)
        }
        foreach ($file in [System.IO.Directory]::GetFiles($dir)) {
            $full = [System.IO.Path]::GetFullPath($file)
            if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
                throw "Path is outside the repo: $full"
            }
            $list.Add($full.Substring($prefix.Length).Replace('\', '/'))
        }
    }
    $array = $list.ToArray()
    [Array]::Sort($array, [StringComparer]::Ordinal)
    $sorted = New-Object System.Collections.Generic.List[string]
    foreach ($item in $array) {
        $sorted.Add($item)
    }
    return ,$sorted
}

function Get-WorktreeState {
    $tracked = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $dirty = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $listed = & git -c core.quotepath=off -C $RepoRoot ls-files -- src
    if ($LASTEXITCODE -ne 0) {
        throw 'git ls-files failed.'
    }
    foreach ($line in @($listed)) {
        $rel = ([string]$line).Trim()
        if ([string]::IsNullOrWhiteSpace($rel)) {
            continue
        }
        [void]$tracked.Add($rel.Replace('\', '/'))
    }
    $changed = & git -c core.quotepath=off -C $RepoRoot diff --name-only HEAD -- src
    if ($LASTEXITCODE -ne 0) {
        throw 'git diff failed.'
    }
    foreach ($line in @($changed)) {
        $rel = ([string]$line).Trim()
        if ([string]::IsNullOrWhiteSpace($rel)) {
            continue
        }
        [void]$dirty.Add($rel.Replace('\', '/'))
    }
    $state = [pscustomobject]@{
        Tracked = $tracked
        Dirty = $dirty
    }
    return ,$state
}

function Get-RepoFullPath {
    param([string]$Relative)
    $root = [System.IO.Path]::GetFullPath($RepoRoot).TrimEnd('\')
    return [System.IO.Path]::GetFullPath((Join-Path $root ($Relative.Replace('/', '\'))))
}

function Measure-SrcFile {
    param([string]$FullPath)
    $lines = [System.IO.File]::ReadAllLines($FullPath).Length
    $size = (New-Object System.IO.FileInfo -ArgumentList $FullPath).Length
    $measured = New-Object System.Collections.Specialized.OrderedDictionary
    $measured['lines'] = [int]$lines
    if ($size -le [int]::MaxValue -and $size -ge [int]::MinValue) {
        $measured['size'] = [int]$size
    }
    else {
        $measured['size'] = [long]$size
    }
    return ,$measured
}

function Get-PartialLabel {
    param([string]$FullPath)
    $names = @(
        'MainWindow',
        'SlotTreeView',
        'SheetView',
        'AppCatalog',
        'GeometryStore',
        'JobStore',
        'PageStore',
        'Ingest'
    )
    $text = [System.IO.File]::ReadAllText($FullPath)
    $xmatches = [regex]::Matches($text, 'x:Class\s*=\s*(''([^'']*)''|"([^"]*)")')
    $leaves = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    foreach ($m in $xmatches) {
        $cls = ''
        if ($m.Groups[3].Success -and -not [string]::IsNullOrEmpty($m.Groups[3].Value)) {
            $cls = $m.Groups[3].Value
        }
        elseif ($m.Groups[2].Success) {
            $cls = $m.Groups[2].Value
        }
        $leaf = $cls
        $dot = $cls.LastIndexOf('.')
        if ($dot -ge 0 -and $dot -lt ($cls.Length - 1)) {
            $leaf = $cls.Substring($dot + 1)
        }
        if (-not [string]::IsNullOrEmpty($leaf)) {
            [void]$leaves.Add($leaf)
        }
    }
    $hits = New-Object System.Collections.Generic.List[string]
    foreach ($name in $names) {
        $classPattern = 'partial\s+class\s+' + [regex]::Escape($name) + '\b'
        $classHit = [regex]::IsMatch($text, $classPattern)
        if ($classHit -or $leaves.Contains($name)) {
            $hits.Add($name)
        }
    }
    return ($hits -join ';')
}

function New-FileRecord {
    param([string]$Path, $Lines, $Size, [string]$Owns, [string]$Job, $Concerns, [string]$Partial)
    $rec = New-Object System.Collections.Specialized.OrderedDictionary
    $rec['path'] = $Path
    $rec['lines'] = $Lines
    $rec['size'] = $Size
    $rec['owns'] = $Owns
    $rec['job'] = $Job
    $rec['concerns'] = $Concerns
    $rec['partial'] = $Partial
    return ,$rec
}

function Compare-LargeFile {
    param($Left, $Right)
    $leftLines = [int]$Left['lines']
    $rightLines = [int]$Right['lines']
    if ($leftLines -ne $rightLines) {
        if ($leftLines -gt $rightLines) {
            return ([int]-1)
        }
        return 1
    }
    return [StringComparer]::Ordinal.Compare([string]$Left['path'], [string]$Right['path'])
}

function Select-LargeFiles {
    param($FileRecords)
    $best = New-Object System.Collections.Generic.List[object]
    foreach ($rec in $FileRecords) {
        $place = $best.Count
        for ($i = 0; $i -lt $best.Count; $i++) {
            if ((Compare-LargeFile $rec $best[$i]) -lt 0) {
                $place = $i
                break
            }
        }
        if ($place -ge 5) {
            continue
        }
        $best.Insert($place, $rec)
        if ($best.Count -gt 5) {
            $best.RemoveAt(5)
        }
    }
    $labels = New-Object System.Collections.Generic.List[string]
    foreach ($rec in $best) {
        $labels.Add(('{0} ({1})' -f [string]$rec['path'], [int]$rec['lines']))
    }
    return ,$labels
}

function New-FilesSummary {
    param($FileRecords)
    $totalLines = [long]0
    $over = New-Object System.Collections.Generic.List[string]
    $counts = New-Object 'System.Collections.Generic.Dictionary[string,int]' ([StringComparer]::Ordinal)
    foreach ($rec in $FileRecords) {
        $totalLines += [long]$rec['lines']
        if ([int]$rec['concerns'] -gt 1) {
            $over.Add([string]$rec['path'])
        }
        $partial = [string]$rec['partial']
        if ($counts.ContainsKey($partial)) {
            $counts[$partial] = [int]$counts[$partial] + 1
        }
        else {
            $counts[$partial] = 1
        }
    }
    $groupKeys = New-Object System.Collections.Generic.List[string]
    foreach ($key in $counts.Keys) {
        $groupKeys.Add($key)
    }
    $groupKeys.Sort([StringComparer]::Ordinal)
    $groups = New-Object System.Collections.Specialized.OrderedDictionary
    foreach ($key in $groupKeys) {
        $groups[$key] = [int]$counts[$key]
    }
    $summary = New-Object System.Collections.Specialized.OrderedDictionary
    $summary['generated'] = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ', [System.Globalization.CultureInfo]::InvariantCulture)
    $summary['totalFiles'] = [int]$FileRecords.Count
    if ($totalLines -le [int]::MaxValue -and $totalLines -ge [int]::MinValue) {
        $summary['totalLines'] = [int]$totalLines
    }
    else {
        $summary['totalLines'] = $totalLines
    }
    $summary['concernsOver1'] = $over
    $summary['largeFiles'] = (Select-LargeFiles $FileRecords)
    $summary['partialGroups'] = $groups
    return ,$summary
}

function Write-InventoryJson {
    param($Root, [string]$Path)
    $json = Format-JsonValue $Root 0
    $json = $json.Replace("`r`n", "`n").Replace("`r", "`n")
    if (-not $json.EndsWith("`n")) {
        $json += "`n"
    }
    $encoding = New-Object System.Text.UTF8Encoding -ArgumentList $false
    $temp = $Path + '.tmp'
    try {
        [System.IO.File]::WriteAllText($temp, $json, $encoding)
        [System.IO.File]::Copy($temp, $Path, $true)
    }
    finally {
        if ([System.IO.File]::Exists($temp)) {
            [System.IO.File]::Delete($temp)
        }
    }
}

function Join-PathList {
    param($Items)
    $sorted = New-Object System.Collections.Generic.List[string]
    foreach ($item in $Items) {
        $sorted.Add([string]$item)
    }
    $sorted.Sort([StringComparer]::Ordinal)
    return ($sorted -join ', ')
}

function Invoke-FilesRefresh {
    param([string[]]$FileArguments)
    $parsed = Get-FilesArguments -FileArguments $FileArguments
    $inventoryPath = Join-Path $RepoRoot 'files.json'
    $oldByPath = Read-FilesInventory $inventoryPath
    $diskPaths = Get-SrcPaths
    $work = Get-WorktreeState
    $records = New-Object System.Collections.Generic.List[object]
    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $needOwns = New-Object System.Collections.Generic.List[string]
    $needConcerns = New-Object System.Collections.Generic.List[string]
    foreach ($path in $diskPaths) {
        [void]$seen.Add($path)
        $isNamed = $parsed.Named.Contains($path)
        $old = $null
        if ($oldByPath.ContainsKey($path)) {
            $old = $oldByPath[$path]
        }
        $full = Get-RepoFullPath $path
        if ($null -eq $old) {
            $hasOwns = $parsed.Owns.ContainsKey($path)
            $hasConcerns = $parsed.Concerns.ContainsKey($path)
            if (-not $hasOwns) {
                $needOwns.Add($path)
            }
            if (-not $hasConcerns) {
                $needConcerns.Add($path)
            }
            if (-not $hasOwns -or -not $hasConcerns) {
                continue
            }
            $measured = Measure-SrcFile $full
            $records.Add((New-FileRecord $path $measured['lines'] $measured['size'] $parsed.Owns[$path] '' $parsed.Concerns[$path] (Get-PartialLabel $full)))
            continue
        }
        $isDirty = $work.Dirty.Contains($path) -or -not $work.Tracked.Contains($path)
        if ($isNamed -or -not $isDirty) {
            $measured = Measure-SrcFile $full
            $lines = $measured['lines']
            $size = $measured['size']
        }
        else {
            $lines = $old['lines']
            $size = $old['size']
        }
        $concerns = $old['concerns']
        if ($isNamed -and $parsed.Concerns.ContainsKey($path)) {
            $concerns = $parsed.Concerns[$path]
        }
        if ($isNamed) {
            $partial = Get-PartialLabel $full
        }
        else {
            $partial = [string]$old['partial']
        }
        $records.Add((New-FileRecord $path $lines $size ([string]$old['owns']) ([string]$old['job']) $concerns $partial))
    }
    if ($needOwns.Count -gt 0) {
        throw ('New path requires owns: ' + (Join-PathList $needOwns))
    }
    if ($needConcerns.Count -gt 0) {
        throw ('New path requires concerns: ' + (Join-PathList $needConcerns))
    }
    $missingNamed = New-Object System.Collections.Generic.List[string]
    foreach ($path in $parsed.Named) {
        if (-not $seen.Contains($path)) {
            $missingNamed.Add($path)
        }
    }
    if ($missingNamed.Count -gt 0) {
        throw ('Named path is not a src file outside bin and obj: ' + (Join-PathList $missingNamed))
    }
    $summary = New-FilesSummary $records
    $root = New-Object System.Collections.Specialized.OrderedDictionary
    $root['summary'] = $summary
    $root['files'] = $records
    Write-InventoryJson $root $inventoryPath
    Write-Output ('files.json ' + $records.Count)
}

$command = $null
$asJson = $false
$filesArgs = New-Object System.Collections.Generic.List[string]
foreach ($arg in $args) {
    if ($arg -eq '--help' -or $arg -eq '-h' -or $arg -eq '-?' -or $arg -eq '/?' -or $arg -eq 'help') {
        Show-Help
        return
    }
    if ($null -eq $command) {
        if ($arg -eq '--json') {
            $asJson = $true
            continue
        }
        if ($arg.StartsWith('-')) {
            [Console]::Error.WriteLine("Unknown option: $arg")
            Show-Help
            return
        }
        $command = $arg
        continue
    }
    if ($command.ToLowerInvariant() -eq 'files') {
        $filesArgs.Add([string]$arg)
        continue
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
    [Console]::Error.WriteLine("Unexpected argument: $arg")
    Show-Help
    return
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
    'files' {
        if ($asJson) {
            [Console]::Error.WriteLine('Unknown option: --json')
            Show-Help
            return
        }
        Invoke-FilesRefresh -FileArguments $filesArgs.ToArray()
    }
    default {
        [Console]::Error.WriteLine("Unknown subcommand: $command")
        Show-Help
    }
}
