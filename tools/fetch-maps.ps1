param([switch]$Download, [string]$EdgePath = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe')
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$data = Join-Path $root 'data'
$source = Join-Path $data 'sources'
New-Item -ItemType Directory -Force $source | Out-Null
function Write-Utf8($path,$text) { [IO.File]::WriteAllText($path,$text,(New-Object Text.UTF8Encoding($false))) }
function GitHub-File($repo,$path,$out) {
    $r=Invoke-RestMethod ('https://api.github.com/repos/'+$repo+'/contents/'+$path+'?ref=main')
    [IO.File]::WriteAllBytes($out,[Convert]::FromBase64String($r.content))
}
$meta=Join-Path $source 'upstream-maps.json'
if($Download -or !(Test-Path $meta)) { GitHub-File 'the-hideout/tarkov-dev' 'src/data/maps.json' $meta }
$upstream=[IO.File]::ReadAllText($meta)|ConvertFrom-Json
$specs=@(
 @('customs','customs','海关 Customs','Customs'),
 @('woods','woods','森林 Woods','Woods'),
 @('interchange','interchange','立交桥 Interchange','Interchange'),
 @('factory','factory','工厂 Factory','Factory'),
 @('shoreline','shoreline','海岸线 Shoreline','Shoreline'),
 @('reserve','reserve','储备站 Reserve','Reserve'),
 @('lighthouse','lighthouse','灯塔 Lighthouse','Lighthouse'),
 @('streets','streets-of-tarkov','塔科夫街区 Streets','StreetsOfTarkov'),
 @('groundzero','ground-zero','零号地带 Ground Zero','GroundZero')
)
$result=@(); $checks=@()
foreach($spec in $specs) {
    $id=$spec[0]; $m=($upstream|Where-Object normalizedName -eq $spec[1]).maps[0]
    $svgPath=Join-Path $source ($spec[3]+'.svg')
    if($Download -or !(Test-Path $svgPath)) { Invoke-WebRequest $m.svgPath -UseBasicParsing -OutFile $svgPath }
    [xml]$svg=[IO.File]::ReadAllText($svgPath)
    $vb=($svg.DocumentElement.GetAttribute('viewBox') -split '[ ,]+')|ForEach-Object {[double]::Parse($_,[Globalization.CultureInfo]::InvariantCulture)}
    $width=2048; $height=[int][Math]::Round($width*$vb[3]/$vb[2])
    # Explicitly stretch the source to the Leaflet SVG overlay rectangle: no preserveAspectRatio letterboxing.
    $svg.DocumentElement.SetAttribute('preserveAspectRatio','none')
    $svg.DocumentElement.SetAttribute('width','100%'); $svg.DocumentElement.SetAttribute('height','100%')
    foreach($g in @($svg.DocumentElement.ChildNodes)) {
        if($g.LocalName -eq 'g' -and $g.GetAttribute('id') -and $g.GetAttribute('id') -ne $m.svgLayer -and $g.GetAttribute('data-keep-with-group') -ne $m.svgLayer) { $g.SetAttribute('display','none') }
    }
    $html='<!doctype html><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:#172426;overflow:hidden}svg{display:block;width:100vw;height:100vh}</style>'+$svg.OuterXml
    $htmlPath=Join-Path $source ($id+'-render.html'); Write-Utf8 $htmlPath $html
    $png=Join-Path $data ($id+'.png')
    $url='file:///'+($htmlPath -replace '\\','/')
    # Redirect native stderr separately: Edge writes diagnostics even for successful screenshots.
    $proc=Start-Process -FilePath $EdgePath -ArgumentList @('--headless','--disable-gpu','--no-first-run','--hide-scrollbars','--force-device-scale-factor=1',"--window-size=$width,$height",("--screenshot=`"$png`""),"`"$url`"") -Wait -PassThru -NoNewWindow -RedirectStandardError (Join-Path $source ($id+'-edge.log'))
    if($proc.ExitCode -ne 0 -or !(Test-Path $png)){throw "Edge failed rendering $id"}
    $image=[Drawing.Image]::FromFile($png); $actualWidth=$image.Width; $actualHeight=$image.Height; $image.Dispose()
    if($actualWidth -ne $width -or $actualHeight -ne $height){throw "Unexpected dimensions for $id"}
    $bounds=$m.bounds; if($m.svgBounds){$bounds=$m.svgBounds}
    $xs=@([double]$bounds[0][0],[double]$bounds[1][0]); $zs=@([double]$bounds[0][1],[double]$bounds[1][1])
    $ang=[double]$m.coordinateRotation*[Math]::PI/180; $cs=[Math]::Round([Math]::Cos($ang),12); $sn=[Math]::Round([Math]::Sin($ang),12)
    $corners=@(); foreach($x in $xs){foreach($z in $zs){$corners+=,@(($cs*$x-$sn*$z),(-$sn*$x-$cs*$z))}}
    $px=@($corners|ForEach-Object {$_[0]}); $py=@($corners|ForEach-Object {$_[1]})
    $minX=($px|Measure-Object -Minimum).Minimum; $maxX=($px|Measure-Object -Maximum).Maximum
    $minY=($py|Measure-Object -Minimum).Minimum; $maxY=($py|Measure-Object -Maximum).Maximum
    $dx=$maxX-$minX; $dy=$maxY-$minY
    $aff=@(($cs/$dx),(-$sn/$dx),(-$minX/$dx),(-$sn/$dy),(-$cs/$dy),(-$minY/$dy))
    # Inverse of [u,v]=[R(x,z)-min]/range; screen R is its own inverse.
    $left=$cs*$minX-$sn*$minY; $top=-$sn*$minX-$cs*$minY
    $right=$cs*$maxX-$sn*$maxY; $bottom=-$sn*$maxX-$cs*$maxY
    $entry=[ordered]@{id=$id;name=$spec[2];image=($id+'.png');left=$left;top=$top;right=$right;bottom=$bottom;affine=$aff;width=$width;height=$height;floor=$m.svgLayer;source=$m.svgPath;author=$m.author;license='CC BY-NC-SA 4.0; see MAP-SOURCES.md';coordinateRotation=$m.coordinateRotation}
    $result += [pscustomobject]$entry
    $uv=@(); foreach($x in $xs){foreach($z in $zs){$u=$aff[0]*$x+$aff[1]*$z+$aff[2];$v=$aff[3]*$x+$aff[4]*$z+$aff[5]; if([Math]::Abs($u-[Math]::Round($u)) -gt 1e-8 -or [Math]::Abs($v-[Math]::Round($v)) -gt 1e-8){throw "Corner transform failed for $id"}; $uv+=,@($x,$z,$u,$v)}}
    $checks += [pscustomobject]@{id=$id;width=$actualWidth;height=$actualHeight;bytes=(Get-Item $png).Length;sha256=(Get-FileHash $png -Algorithm SHA256).Hash;worldCornersUV=$uv}
    Write-Output "$id $width x $height OK"
}
# Labs has no current SVG bounds in upstream metadata. Use the calibrated raster tile layer.
# Leaflet displays these 256px server tiles at tileSize=175. At z=2, a 4x4 tile
# mosaic spans 700x700 CRS screen pixels, saved at its native 1024x1024 resolution.
$lab=($upstream|Where-Object normalizedName -eq 'the-lab').maps[0]
$tileFolder=Join-Path $source 'labs-tiles'; New-Item -ItemType Directory -Force $tileFolder | Out-Null
$mosaic=New-Object Drawing.Bitmap(1024,1024); $g=[Drawing.Graphics]::FromImage($mosaic); $g.Clear([Drawing.Color]::FromArgb(23,36,38))
$tileLog=@()
for($ty=0;$ty -lt 4;$ty++){for($tx=0;$tx -lt 4;$tx++){
    $url=$lab.tilePath.Replace('{z}','2').Replace('{x}',[string]$tx).Replace('{y}',[string]$ty)
    $path=Join-Path $tileFolder ("2-$tx-$ty.png")
    try {
        if($Download -or !(Test-Path $path)){Invoke-WebRequest $url -UseBasicParsing -OutFile $path}
        $tile=[Drawing.Image]::FromFile($path)
        if($tile.Width -ne 256 -or $tile.Height -ne 256){throw "Unexpected tile dimensions"}
        $g.DrawImageUnscaled($tile,($tx*256),($ty*256)); $tile.Dispose()
        $tileLog+=[pscustomobject]@{x=$tx;y=$ty;status='ok';url=$url}
    } catch {
        if($_.Exception.Response.StatusCode.value__ -ne 404){throw}
        $tileLog+=[pscustomobject]@{x=$tx;y=$ty;status='404-background';url=$url}
    }
}}
$g.Dispose(); $labPng=Join-Path $data 'labs.png'; $mosaic.Save($labPng,[Drawing.Imaging.ImageFormat]::Png); $mosaic.Dispose()
$k=4.0/700.0; $sx=[double]$lab.transform[0];$mx=[double]$lab.transform[1];$sy=[double]$lab.transform[2];$my=[double]$lab.transform[3]
$labAffine=@(0,($sx*$k),($mx*$k),($sy*$k),0,($my*$k))
$result += [pscustomobject][ordered]@{id='labs';name='实验室 Labs';image='labs.png';left=(-$my/$sy);top=(-$mx/$sx);right=((175-$my)/$sy);bottom=((175-$mx)/$sx);affine=$labAffine;width=1024;height=1024;floor='First Level / 1st';source=$lab.tilePath;author=$lab.author;license='Raster asset license not explicitly stated; see MAP-SOURCES.md';coordinateRotation=270;tileZoom=2;tileSize=175}
$checks += [pscustomobject]@{id='labs';width=1024;height=1024;bytes=(Get-Item $labPng).Length;sha256=(Get-FileHash $labPng -Algorithm SHA256).Hash;tiles=$tileLog;note='Tile CRS scale preserved: 256 source pixels per 175 Leaflet display pixels at zoom 2.'}
Write-Utf8 (Join-Path $data 'maps.json') (@{maps=$result}|ConvertTo-Json -Depth 12)
Write-Utf8 (Join-Path $data 'validation.json') (@{validatedAtUtc=[datetime]::UtcNow.ToString('o');method='GDI+ Image.FromFile dimensions; four-corner affine checks';maps=$checks}|ConvertTo-Json -Depth 12)
