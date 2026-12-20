# Rebuild minimal offline point data from the Tarkov.dev Regular game-mode mirror.
# Windows PowerShell 5.1+; keep the text constants ASCII, with non-ASCII translations from upstream.
[CmdletBinding()]
param([switch]$TasksOnly)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$source = 'https://json.tarkov.dev/regular/'

# Windows PowerShell's ConvertFrom-Json rejects keys differing only by case in items_zh/items_en.
if ($PSVersionTable.PSEdition -eq 'Desktop') {
    Add-Type -AssemblyName System.Web.Extensions
    $serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer
    $serializer.MaxJsonLength = 30000000
}

function Convert-Dictionary([string]$Text) {
    if ($PSVersionTable.PSEdition -eq 'Desktop') { return $serializer.DeserializeObject($Text) }
    return (ConvertFrom-Json -InputObject $Text -AsHashtable -Depth 100)
}

function Get-Resource([string]$Name) {
    $client = New-Object Net.WebClient
    try {
        $bytes = $client.DownloadData($source + $Name)
        $sha = [Security.Cryptography.SHA256]::Create()
        try { $hash = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','').ToLowerInvariant() }
        finally { $sha.Dispose() }
        Write-Host "Downloaded $Name ($($bytes.Length) bytes; sha256 $hash)"
        $snapshot[$Name] = $hash
        $parsed = Convert-Dictionary ([Text.Encoding]::UTF8.GetString($bytes))
        if ($null -eq $parsed['data']) { throw "Missing data at $Name" }
        return $parsed['data']
    }
    finally { $client.Dispose() }
}

function Get-Translation($Chinese, $English, [string]$Key) {
    if (!$Key) { return $null }
    if ($Chinese[$Key] -is [string] -and $Chinese[$Key].Trim()) { return $Chinese[$Key].Trim() }
    if ($English[$Key] -is [string] -and $English[$Key].Trim()) { return $English[$Key].Trim() }
    return $null
}

function Get-TaskId($Entry) {
    $id = [string]$Entry.Value['id']
    if ([string]::IsNullOrWhiteSpace($id)) { $id = [string]$Entry.Key }
    return $id
}

function Normalize-TaskText([string]$Text, [int]$MaxLength) {
    $text = [regex]::Replace($Text.Trim(), '\s+', ' ')
    if ($text.Length -le $MaxLength) { return $text }
    $end = $MaxLength - 1
    if ([char]::IsHighSurrogate($text[$end - 1])) { $end-- }
    return $text.Substring(0, $end).TrimEnd() + [char]0x2026
}

function Write-TaskDirectory($Tasks, $Chinese, $English) {
    $uniqueIds = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $rows = New-Object 'System.Collections.Generic.List[object]'
    $missingName = 0
    foreach ($entry in ($Tasks.GetEnumerator() | Sort-Object Key)) {
        $task = $entry.Value
        $id = Get-TaskId $entry
        $name = Get-Translation $Chinese $English $task['name']
        if (!$name) { $missingName++; continue }
        if ([string]::IsNullOrWhiteSpace($id) -or !$uniqueIds.Add($id)) { throw "Missing or duplicate task directory ID: $id" }

        $searchParts = New-Object 'System.Collections.Generic.List[string]'
        $summaryParts = New-Object 'System.Collections.Generic.List[string]'
        $seenText = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
        $seenSummary = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
        foreach ($objective in $task['objectives']) {
            if ($null -eq $objective) { continue }
            $key = $objective['description']
            $text = Get-Translation $Chinese $English $key
            $textEn = Get-Translation $English $English $key
            if ($text) {
                $text = Normalize-TaskText $text 200
                if ($seenSummary.Add($text) -and $summaryParts.Count -lt 2) { $summaryParts.Add($text) }
                if ($seenText.Add($text)) { $searchParts.Add($text) }
            }
            if ($textEn) {
                $textEn = Normalize-TaskText $textEn 200
                if ($seenText.Add($textEn)) { $searchParts.Add($textEn) }
            }
        }
        $nameEn = Get-Translation $English $English $task['name']
        $row = [ordered]@{ id=$id; name=$name }
        if ($nameEn) { $row['nameEn'] = $nameEn }
        if ($summaryParts.Count -gt 0) { $row['summary'] = $summaryParts -join "`n" }
        if ($searchParts.Count -gt 0) { $row['searchText'] = Normalize-TaskText ($searchParts -join ' / ') 1000 }
        $rows.Add($row)
    }
    if ($rows.Count -lt 200 -or ($rows.Count + $missingName) -ne $Tasks.Count) {
        throw "Unexpected task directory coverage: $($rows.Count) named, $missingName unnamed, $($Tasks.Count) upstream"
    }

    $poi = Convert-Dictionary ([IO.File]::ReadAllText((Join-Path $root 'data/poi.json')))
    $linked = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
    $pointCount = 0
    foreach ($point in $poi['points']) {
        if ($point['category'] -ne 'quest') { continue }
        $id = [string]$point['taskId']
        if (!$uniqueIds.Contains($id)) { throw "Task directory missing the bundled point's task ID: $id" }
        [void]$linked.Add($id)
        $pointCount++
    }
    if ($linked.Count -eq 0) { throw 'No task IDs linked to the bundled POIs' }

    $path = Join-Path $root 'data/tasks.json'
    $json = ConvertTo-Json -InputObject ([ordered]@{ tasks=$rows.ToArray() }) -Depth 5 -Compress
    [IO.File]::WriteAllText($path, $json + [Environment]::NewLine, (New-Object Text.UTF8Encoding($false)))
    Write-Host "Wrote $($rows.Count) named tasks from $($Tasks.Count) upstream entries ($missingName unnamed omitted) to $path"
    Write-Host "With bundled markers: $($linked.Count) tasks / $pointCount points. Without bundled markers: $($rows.Count - $linked.Count) tasks."
}

if ($TasksOnly) {
    $snapshot = [ordered]@{}
    $tasks = (Get-Resource 'tasks')['tasks']
    $tasksZh = Get-Resource 'tasks_zh'; $tasksEn = Get-Resource 'tasks_en'
    Write-TaskDirectory $tasks $tasksZh $tasksEn
    return
}

function Test-Position($Position) {
    if ($null -eq $Position -or $null -eq $Position['x'] -or $null -eq $Position['y'] -or $null -eq $Position['z']) { return $false }
    foreach ($coord in @('x','y','z')) {
        if ($Position[$coord] -is [string] -or $Position[$coord] -is [bool]) { return $false }
        $number = [double]$Position[$coord]
        if ([double]::IsNaN($number) -or [double]::IsInfinity($number) -or [Math]::Abs($number) -gt 1000000) { return $false }
    }
    return ([double]$Position['x'] -ne 0 -or [double]$Position['y'] -ne 0 -or [double]$Position['z'] -ne 0)
}

function Test-Bounds($Map, $Position) {
    $x = [double]$Position['x']; $z = [double]$Position['z']
    $a = $Map['affine']
    if ($null -ne $a -and $a.Count -eq 6) {
        $u = $a[0]*$x + $a[1]*$z + $a[2]
        $v = $a[3]*$x + $a[4]*$z + $a[5]
    }
    else {
        $u = ($x - $Map['left']) / ($Map['right'] - $Map['left'])
        $v = ($z - $Map['top']) / ($Map['bottom'] - $Map['top'])
    }
    return ($u -ge -1e-9 -and $v -ge -1e-9 -and $u -le (1+1e-9) -and $v -le (1+1e-9))
}

function Get-HorizontalDistanceSquared($A, $B) {
    $dx = [double]$A['x'] - [double]$B['x']; $dz = [double]$A['z'] - [double]$B['z']
    return ($dx*$dx + $dz*$dz)
}

function Add-Point([string]$MapId, [string]$Category, [string]$Name, $Position, [string]$Detail, [string]$Faction='', [string]$TaskId='', [string]$TaskName='', [string]$ObjectiveName='', [string]$TaskNameEn='', [string]$ObjectiveNameEn='') {
    if (!$Name -or !(Test-Position $Position)) { $rejected['invalid']++; return }
    if (!(Test-Bounds $catalog[$MapId] $Position)) { $rejected['outside']++; return }
    $factionText = switch ($Faction) { 'PMC' { 'PMC' } 'Scav' { 'Scav' } 'Both' { 'Both' } default { '' } }
    $point = [ordered]@{
        mapId = $MapId; category = $Category; name = $Name.Trim()
        x = [Math]::Round([double]$Position['x'], 4); y = [Math]::Round([double]$Position['y'], 4); z = [Math]::Round([double]$Position['z'], 4)
        detail = $Detail; faction = $factionText
    }
    if (!(Test-Bounds $catalog[$MapId] $point)) { $point.x = [double]$Position['x']; $point.z = [double]$Position['z'] }
    $fingerprint = '{0}|{1}|{2}|{3}|{4:R}|{5:R}|{6:R}' -f $MapId,$Category,$point.name,$factionText,$point.x,$point.y,$point.z
    if ($Category -eq 'quest') {
        if ([string]::IsNullOrWhiteSpace($TaskId) -or [string]::IsNullOrWhiteSpace($TaskName) -or [string]::IsNullOrWhiteSpace($ObjectiveName)) {
            throw "Task point lacks a stable ID, task name, or objective name: $Name"
        }
        $point['taskId'] = $TaskId
        $point['taskName'] = $TaskName
        $point['objectiveName'] = $ObjectiveName
        if (![string]::IsNullOrWhiteSpace($TaskNameEn)) { $point['taskNameEn'] = $TaskNameEn }
        if (![string]::IsNullOrWhiteSpace($ObjectiveNameEn)) { $point['objectiveNameEn'] = $ObjectiveNameEn }
        $fingerprint += '|' + $TaskId
    }
    if (!$unique.Add($fingerprint)) { $rejected['duplicate']++; return }
    $points.Add($point)
}

$idByMap = [ordered]@{
    customs='56f40101d2720b2a4d8b45d6'; woods='5704e3c2d2720bac5b8b4567'; interchange='5714dbc024597771384a510d'
    factory='55f2d3fd4bdc2d5f408b4567'; shoreline='5704e554d2720bac5b8b456e'; reserve='5704e5fad2720bc05b8b4567'
    lighthouse='5704e4dad2720bb55b8b4567'; streets='5714dc692459777137212e12'; groundzero='653e6760052c01c1c805532f'
    labs='5b0fc42d86f7744a585f9105'
}
$variantByMap = @{ factory='Day Factory only.'; groundzero='Base Ground Zero (PMC levels 1-20); 21+ is not included.'; labs='Normal Labs only.' }
$mapById = @{}
$catalog = @{}
foreach ($row in (Convert-Dictionary ([IO.File]::ReadAllText((Join-Path $root 'data/maps.json'))))['maps']) { $catalog[$row['id']] = $row }
foreach ($mapId in $idByMap.Keys) {
    if (!$catalog.ContainsKey($mapId)) { throw "Missing bundled calibration for $mapId" }
    $mapById[$idByMap[$mapId]] = $mapId
}

$snapshot = [ordered]@{}
$maps = (Get-Resource 'maps')['maps']
$mapsZh = Get-Resource 'maps_zh'; $mapsEn = Get-Resource 'maps_en'
$itemsZh = Get-Resource 'items_zh'; $itemsEn = Get-Resource 'items_en'
$tasks = (Get-Resource 'tasks')['tasks']
$tasksZh = Get-Resource 'tasks_zh'; $tasksEn = Get-Resource 'tasks_en'
$points = New-Object 'System.Collections.Generic.List[object]'
$unique = New-Object 'System.Collections.Generic.HashSet[string]'
$rejected = @{invalid=0; outside=0; duplicate=0; sampledHazards=0; unresolved=0}

foreach ($mapId in $idByMap.Keys) {
    $map = $maps[$idByMap[$mapId]]
    if ($null -eq $map) { throw "Upstream map id missing: $mapId" }
    $variant = $variantByMap[$mapId]
    foreach ($extract in $map['extracts']) {
        $faction = switch ($extract['faction']) { 'pmc' { 'PMC' } 'scav' { 'Scav' } 'shared' { 'Both' } default { $null } }
        $name = Get-Translation $mapsZh $mapsEn $extract['name']
        if (!$name -or !$faction) { $rejected['unresolved']++; continue }
        $detail = 'Extraction point. Check in-raid availability and requirements.'
        $transfer = $extract['transferItem']
        if ($null -ne $transfer -and $transfer['item'] -and $transfer['count'] -gt 0) {
            $itemName = Get-Translation $itemsZh $itemsEn ($transfer['item'] + ' Name')
            if ($itemName) { $detail += (' Listed transfer item: {0} x{1} (base amount).' -f $itemName, $transfer['count']) }
        }
        if ($variant) { $detail += ' ' + $variant }
        Add-Point $mapId 'extract' $name $extract['position'] $detail $faction
    }

    foreach ($transit in $map['transits']) {
        $name = Get-Translation $mapsZh $mapsEn $transit['description']
        $target = $maps[$transit['map']]
        $destination = if ($null -ne $target) { Get-Translation $mapsZh $mapsEn $target['name'] }
        if (!$name -and $destination) { $name = 'Transit to ' + $destination }
        if (!$name) { $rejected['unresolved']++; continue }
        $detail = 'Cross-map transit, not a regular extraction. Check in-raid availability.'
        if ($variant) { $detail += ' ' + $variant }
        Add-Point $mapId 'transit' $name $transit['position'] $detail
    }

    foreach ($switch in $map['switches']) {
        $name = Get-Translation $mapsZh $mapsEn $switch['name']
        if (!$name) { $rejected['unresolved']++; continue }
        Add-Point $mapId 'landmark' $name $switch['position'] 'Named control or switch. Some controls only affect a specific door, extract or alarm.'
    }

    foreach ($lock in $map['locks']) {
        if ($lock['lockType'] -ne 'door' -or !$lock['key']) { continue }
        $name = Get-Translation $itemsZh $itemsEn ($lock['key'] + ' Name')
        if (!$name) { $rejected['unresolved']++; continue }
        $detail = 'Locked door; label is the required key or keycard.'
        if ($lock['needsPower'] -eq $true) { $detail += ' Also requires power.' }
        Add-Point $mapId 'landmark' $name $lock['position'] $detail
    }

    foreach ($stop in $map['btrStops']) {
        $name = Get-Translation $mapsZh $mapsEn $stop['name']
        if (!$name) { $rejected['unresolved']++; continue }
        Add-Point $mapId 'landmark' ('BTR - ' + $name) $stop 'Named BTR stop, not the current position of the vehicle.'
    }

    $dangerRepresentatives = New-Object 'System.Collections.Generic.List[object]'
    foreach ($hazard in @($map['hazards'] | Sort-Object {$_['id']})) {
        if ($null -eq $hazard) { continue }
        $pos = $hazard['position']; $kind = $hazard['hazardType']
        if (!(Test-Position $pos)) { $rejected['invalid']++; continue }
        if (!(Test-Bounds $catalog[$mapId] $pos)) { $rejected['outside']++; continue }
        $name = Get-Translation $mapsZh $mapsEn $hazard['name']
        if (!$name) { $rejected['unresolved']++; continue }
        $near = $false
        foreach ($prior in $dangerRepresentatives) {
            if ($prior.kind -eq $kind -and (Get-HorizontalDistanceSquared $prior.pos $pos) -lt (38*38)) { $near = $true; break }
        }
        if ($near) { $rejected['sampledHazards']++; continue }
        $dangerRepresentatives.Add(@{kind=$kind;pos=$pos})
        Add-Point $mapId 'danger' $name $pos 'Representative position from a larger hazard zone, not a precise hazard boundary or a safe route.'
    }
}

foreach ($entry in $tasks.GetEnumerator()) {
    $task = $entry.Value
    $taskId = Get-TaskId $entry
    $taskName = Get-Translation $tasksZh $tasksEn $task['name']
    if (!$taskName) { $rejected['unresolved']++; continue }
    $taskNameEn = Get-Translation $tasksEn $tasksEn $task['name']
    foreach ($objective in $task['objectives']) {
        $kind = $objective['type']
        if ($kind -notin @('visit','mark','plantItem','plantQuestItem','useItem','findQuestItem')) { continue }
        $objectiveText = Get-Translation $tasksZh $tasksEn $objective['description']
        if (!$objectiveText) { continue }
        $objectiveNameEn = Get-Translation $tasksEn $tasksEn $objective['description']
        # Keyed by exact upstream variant; excluded variant records never share a display id.
        $grouped = @{}
        foreach ($zone in $objective['zones']) {
            $id = $zone['map']
            if (!$id -or !$mapById.ContainsKey($id) -or !(Test-Position $zone['position'])) { continue }
            if (!$grouped.ContainsKey($id)) { $grouped[$id] = New-Object 'System.Collections.Generic.List[object]' }
            $grouped[$id].Add(@{pos=$zone['position']; label='Task area'})
        }
        if ($kind -eq 'findQuestItem') {
            foreach ($locations in $objective['possibleLocations']) {
                $id = $locations['map']
                if (!$id -or !$mapById.ContainsKey($id)) { continue }
                if (!$grouped.ContainsKey($id)) { $grouped[$id] = New-Object 'System.Collections.Generic.List[object]' }
                foreach ($pos in $locations['positions']) {
                    if (Test-Position $pos) { $grouped[$id].Add(@{pos=$pos; label='Possible task-item location'}) }
                }
            }
        }
        foreach ($upstreamId in $grouped.Keys) {
            $mapId = $mapById[$upstreamId]
            $representatives = New-Object 'System.Collections.Generic.List[object]'
            foreach ($candidate in $grouped[$upstreamId]) {
                $pos = $candidate.pos
                if (!(Test-Bounds $catalog[$mapId] $pos)) { $rejected['outside']++; continue }
                $close = $false
                foreach ($prior in $representatives) {
                    if ((Get-HorizontalDistanceSquared $prior.pos $pos) -le (5*5) -and [Math]::Abs([double]$prior.pos['y']-[double]$pos['y']) -lt 2) { $close = $true; break }
                }
                if (!$close) { $representatives.Add($candidate) }
            }
            if ($representatives.Count -eq 0) { continue }
            $n = 0
            foreach ($target in $representatives) {
                $n++
                $name = $taskName + ' / ' + $objectiveText
                if ($representatives.Count -gt 1) { $name += (' ({0}/{1})' -f $n,$representatives.Count) }
                $detail = $target.label + '. ' + $objectiveText
                if ($null -ne $task['minPlayerLevel'] -and [int]$task['minPlayerLevel'] -gt 0) { $detail += ' Minimum level: ' + $task['minPlayerLevel'] + '.' }
                if ($variantByMap[$mapId]) { $detail += ' ' + $variantByMap[$mapId] }
                Add-Point $mapId 'quest' $name $target.pos $detail 'PMC' $taskId $taskName $objectiveText $taskNameEn $objectiveNameEn
            }
        }
    }
}

$records = @($points.ToArray() | Sort-Object {$_['mapId']}, {$_['category']}, {$_['name']}, {$_['x']}, {$_['y']}, {$_['z']}, {$_['faction']}, {$_['taskId']})
if ($records.Count -lt 200) { throw "Unexpectedly sparse snapshot: $($records.Count) points" }
$taskNamesById = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
foreach ($marker in $records) {
    if ($marker['category'] -ne 'quest') { continue }
    $id = $marker['taskId']; $name = $marker['taskName']
    if ($taskNamesById.ContainsKey($id) -and $taskNamesById[$id] -cne $name) {
        throw "Task ID $id has inconsistent names: $($taskNamesById[$id]) and $name"
    }
    $taskNamesById[$id] = $name
}
if ($taskNamesById.Count -eq 0) { throw 'Missing task index' }
Write-Host "Indexed $($taskNamesById.Count) unique task IDs"
foreach ($mapId in $idByMap.Keys) {
    $markers = @($records | Where-Object { $_['mapId'] -eq $mapId })
    $extracts = $markers.Where({ $_['category'] -eq 'extract' }).Count
    if ($extracts -eq 0) { throw "No extracts on $mapId" }
    $groups = @($markers | Group-Object {$_['category']} | ForEach-Object { "$($_.Name)=$($_.Count)" })
    Write-Host "$mapId ($($markers.Count)) $($groups -join ' ')"
}

$result = [ordered]@{points=$records}
$json = ConvertTo-Json -InputObject $result -Depth 8
$path = Join-Path $root 'data/poi.json'
[IO.File]::WriteAllText($path, $json + [Environment]::NewLine, (New-Object Text.UTF8Encoding($false)))
Write-Host "Wrote $($records.Count) points to $path, retrieved $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))"
Write-Host ('Omitted: ' + (ConvertTo-Json $rejected -Compress))
