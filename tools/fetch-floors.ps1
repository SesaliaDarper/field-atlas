param([switch]$Download, [string]$EdgePath = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = Split-Path $PSScriptRoot -Parent
$data = Join-Path $root 'data'
$source = Join-Path $data 'sources'
$floorsDir = Join-Path $data 'floors'
New-Item -ItemType Directory -Force $source,$floorsDir | Out-Null
function Write-Utf8($path,$text) { [IO.File]::WriteAllText($path,$text,(New-Object Text.UTF8Encoding($false))) }
$maps = ([IO.File]::ReadAllText((Join-Path $data 'maps.json')) | ConvertFrom-Json).maps
$upstream = [IO.File]::ReadAllText((Join-Path $source 'upstream-maps.json')) | ConvertFrom-Json
$targets = @(
    @{ mapId='interchange'; upstream='interchange'; svg='Interchange.svg'; floors=@(@{id='first'; name='商场二层'; layer='First_Floor'},@{id='second';name='商场三层';layer='Second_Floor'}) },
    @{ mapId='factory'; upstream='factory'; svg='Factory.svg'; floors=@(@{id='second';name='二层';layer='Second_Floor'},@{id='third';name='三层';layer='Third_Floor'},@{id='basement';name='地下室';layer='Basement'}) },
    @{ mapId='reserve'; upstream='reserve'; svg='Reserve.svg'; floors=@(@{id='bunkers';name='地堡';layer='Bunkers'}) },
)
$catalog=@{maps=@()}
foreach($target in $targets) {
    $map = @($maps | Where-Object id -eq $target.mapId)[0]
    if(!$map) { throw "No maps.json calibration for $($target.mapId)" }
    $meta = @($upstream | Where-Object normalizedName -eq $target.upstream)[0].maps[0]
    $svgPath=Join-Path $source $target.svg
    if($Download -or !(Test-Path $svgPath)) { Invoke-WebRequest $meta.svgPath -UseBasicParsing -OutFile $svgPath }
    [xml]$svg=[IO.File]::ReadAllText($svgPath)
    $rootSvg=$svg.DocumentElement
    $vb=($rootSvg.GetAttribute('viewBox') -split '[ ,]+') | ForEach-Object {[double]::Parse($_,[Globalization.CultureInfo]::InvariantCulture)}
    if($vb.Count -ne 4) { throw "Missing SVG viewBox: $svgPath" }
    $width=[int]$map.width; $height=[int]$map.height
    foreach($floor in $target.floors) {
        $groups=@($rootSvg.ChildNodes | Where-Object { $_.LocalName -eq 'g' -and $_.GetAttribute('id') })
        $found=$false
        foreach($g in $groups) {
            if($g.GetAttribute('id') -eq $floor.layer) { $g.RemoveAttribute('display'); $found=$true }
            else { $g.SetAttribute('display','none') }
        }
        if(!$found) { throw "SVG layer $($floor.layer) missing in $($target.svg)" }
        $rootSvg.SetAttribute('preserveAspectRatio','none'); $rootSvg.SetAttribute('width','100%'); $rootSvg.SetAttribute('height','100%')
        $html='<!doctype html><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:#172426;overflow:hidden}svg{display:block;width:100vw;height:100vh}</style>'+$svg.OuterXml
        $htmlPath=Join-Path $source ($target.mapId+'-'+$floor.id+'-render.html'); Write-Utf8 $htmlPath $html
        $png=Join-Path $floorsDir ($target.mapId+'-'+$floor.id+'.png')
        $url='file:///'+($htmlPath -replace '\\','/')
        $proc=Start-Process -FilePath $EdgePath -ArgumentList @('--headless','--disable-gpu','--no-first-run','--hide-scrollbars','--force-device-scale-factor=1',"--window-size=$width,$height",("--screenshot=`"$png`""),"`"$url`"") -Wait -PassThru -NoNewWindow -RedirectStandardError (Join-Path $source ($target.mapId+'-'+$floor.id+'-edge.log'))
        if($proc.ExitCode -ne 0 -or !(Test-Path $png)) { throw "Edge failed rendering $png" }
        $image=[Drawing.Image]::FromFile($png); $actualW=$image.Width; $actualH=$image.Height; $image.Dispose()
        if($actualW -ne $width -or $actualH -ne $height) { throw "Unexpected render dimensions for $png ($actualW x $actualH, expected $width x $height)" }
        Write-Output "$($target.mapId)/$($floor.id): $actualW x $actualH"
    }
}
# Curated supported floor metadata; numeric ranges and x/z bounds are transcribed from upstream extents.
$interchangeMall=@(@{minX=-222;maxX=120;minZ=-327;maxZ=218})
$catalog.maps += @{mapId='interchange';defaultFloorId='ground';floors=@(
    @{id='ground';name='地面层';image='interchange.png';minY=-1000;maxY=25;note='上游地面范围；商场楼层以 mall region+高度规则覆盖，室外/未命中区域回退此层。'},
    @{id='first';name='商场二层';image='floors/interchange-first.png';extents=@(@{minY=25;maxY=34;regions=$interchangeMall})},
    @{id='second';name='商场三层';image='floors/interchange-second.png';extents=@(@{minY=34;maxY=1000;regions=$interchangeMall})}
)}
$catalog.maps += @{mapId='factory';defaultFloorId='ground';floors=@(
    @{id='ground';name='地面层';image='factory.png';minY=-1;maxY=3},
    @{id='second';name='二层';image='floors/factory-second.png';minY=3;maxY=6},
    @{id='third';name='三层';image='floors/factory-third.png';minY=6;maxY=10000},
    @{id='basement';name='地下室';image='floors/factory-basement.png';minY=-10000;maxY=-1}
)}
$reserveRanges=@(
    @{minY=-10000;maxY=-7.27;regions=@(@{minX=18;maxX=128;minZ=-208;maxZ=-33},@{minX=-176;maxX=-46;minZ=-42;maxZ=127})},
    @{minY=-10000;maxY=-12;regions=@(@{minX=-124;maxX=-40;minZ=124;maxZ=189})},
    @{minY=-10000;maxY=18;regions=@(@{minX=-65;maxX=23;minZ=173;maxZ=189})},
    @{minY=-7.27;maxY=-3.2;regions=@(@{minX=19;maxX=74;minZ=-196;maxZ=-149})},
    @{minY=-11;maxY=-4.6;regions=@(@{minX=-274;maxX=-246;minZ=-79;maxZ=-53},@{minX=126;maxX=238;minZ=-26;maxZ=45})}
)
$catalog.maps += @{mapId='reserve';defaultFloorId='ground';floors=@(
    @{id='ground';name='地面层';image='reserve.png';minY=-7;maxY=10000;note='上游地面范围；地堡只在各 extents region+高度同时匹配时选择。'},
    @{id='bunkers';name='地堡';image='floors/reserve-bunkers.png';extents=$reserveRanges}
)}
Write-Utf8 (Join-Path $data 'floors.json') ($catalog | ConvertTo-Json -Depth 16)
Write-Output 'Wrote data/floors.json'
