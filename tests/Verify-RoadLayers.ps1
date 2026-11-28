param([string]$Executable = "$PSScriptRoot/../QuietSnow-v2.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$worldType = $assembly.GetType('WinterDesktop.World')
$areaType = $assembly.GetType('WinterDesktop.ScreenArea')
$painter = $assembly.GetType('WinterDesktop.Painter').GetMethod('Draw',$flags)
$track = $assembly.GetType('WinterDesktop.RoadTraffic')

function Frame([double]$clock, [int]$direction) {
    $world = [Activator]::CreateInstance($worldType,@([int]42))
    $screens = [Activator]::CreateInstance([Collections.Generic.List``1].MakeGenericType($areaType))
    $r = [Drawing.Rectangle]::new(0,0,900,700)
    $screens.Add($areaType.GetConstructors($flags)[0].Invoke(@('test',$r,$r)))
    [void]$worldType.GetMethod('SetScreens',$flags).Invoke($world,@(,$screens))
    [void]$worldType.GetMethod('SetIntensity',$flags).Invoke($world,@([int]0))
    $world.VehicleTime = $clock
    if ($direction -ne 0) {
        $world.ManualCar = 13
        $world.ManualX = 509
        $world.ManualDirection = $direction
        $world.IncidentKind = 2
    }
    $bitmap = [Drawing.Bitmap]::new(900,730)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try { [void]$painter.Invoke($null,@($graphics,$world)) } finally { $graphics.Dispose() }
    ,$bitmap
}

function ForegroundWins($near,$far,$combined) {
    $overlap = 0
    foreach ($x in 467..552) {
        foreach ($y in 635..699) {
            $a = $near.GetPixel($x,$y)
            $b = $far.GetPixel($x,$y)
            $difference = [Math]::Abs([int]$a.R-$b.R)+[Math]::Abs([int]$a.G-$b.G)+[Math]::Abs([int]$a.B-$b.B)
            if ($a.A -ge 249 -and $b.A -ge 220 -and $difference -ge 25) {
                $overlap++
                $seen = $combined.GetPixel($x,$y)
                $error = [Math]::Abs([int]$seen.R-$a.R)+[Math]::Abs([int]$seen.G-$a.G)+[Math]::Abs([int]$seen.B-$a.B)
                if ($error -gt 20) {
                    throw "Far lane painted over the near lane at $x,$y"
                }
            }
        }
    }
    if ($overlap -lt 30) { throw "Insufficient overlap to verify depth: $overlap" }
    $overlap
}

$right = 29 + 650/173
$left = 29 + (1182/173 + 42) + (1041-509)/173
$frames = @((Frame $right 0),(Frame 0 -1),(Frame $right -1),(Frame 0 1),(Frame $left 0),(Frame $left 1))
try {
    $count = (ForegroundWins $frames[0] $frames[1] $frames[2]) + (ForegroundWins $frames[3] $frames[4] $frames[5])
    $w = [Activator]::CreateInstance($worldType,@([int]42))
    $pass = $worldType.GetField('RoadPaintPass',$flags)
    $allow = $track.GetMethod('InRoadPass',$flags)
    foreach ($lane in @(-1,1)) {
        $pass.SetValue($w,[int]$lane)
        foreach ($dir in @(-1,1)) {
            if ($allow.Invoke($null,@($w,[single]$dir,[single]0)) -ne ($dir -eq $lane) -or
                $allow.Invoke($null,@($w,[single]$dir,[single]1)) -ne ($dir -ne $lane)) {
                throw 'An overtake did not switch to the opposing lane'
            }
        }
    }
    "Verified $count overlapping pixels with ordinary and rescue traffic swapping the foreground, plus both overtaking directions."
} finally {
    foreach ($frame in $frames) { $frame.Dispose() }
}
