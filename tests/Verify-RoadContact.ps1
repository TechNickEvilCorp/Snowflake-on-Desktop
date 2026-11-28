param([string]$Executable = "$PSScriptRoot/../QuietSnow-v2.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
function Call($class,$method,[object[]]$argsArray) {
    $m = $asm.GetType("WinterDesktop.$class").GetMethod($method,$flags)
    if ($m.ReturnType -eq [void]) { [void]$m.Invoke($null,$argsArray) }
    else { $m.Invoke($null,$argsArray) }
}
$worldType = $asm.GetType('WinterDesktop.World')
$area = $asm.GetType('WinterDesktop.ScreenArea')
$w = [Activator]::CreateInstance($worldType,@([int]42))
$w.IncidentFrequency = 2
$screens = [Activator]::CreateInstance([Collections.Generic.List``1].MakeGenericType($area))
foreach ($i in 0..1) {
    $r = [Drawing.Rectangle]::new(900*$i,60*$i,900,700)
    $screens.Add($area.GetConstructors($flags)[0].Invoke(@("screen$i",$r,$r)))
}
[void]$worldType.GetMethod('SetScreens',$flags).Invoke($w,@(,$screens))
$grounds = @(foreach ($plow in $worldType.GetField('Plows',$flags).GetValue($w)) {
    $plow.GetType().GetField('Ground',$flags).GetValue($plow)
})
$checked = 0
foreach ($dir in 1,-1) {
    foreach ($run in 2,5) {
        for ($age = 6.0; $age -lt 13.0; $age += 0.1) {
            for ($i=0; $i -lt 2; $i++) {
                Call VehicleOptions BeginPaint @($w)
                $bitmap = [Drawing.Bitmap]::new(1800,800)
                $g = [Drawing.Graphics]::FromImage($bitmap)
                try {
                    $g.SetClip([Drawing.Rectangle]::new(900*$i,0,900,800))
                    $cruise = [single]((2020*0.43-60) + 120 + $age*137)
                    Call RoadTraffic DrawGolfTraffic @($g,$grounds[$i],$w,[single]$dir,$cruise,[int]$run,[single]-110,[single]1910)
                    if (!$w.VehicleHits[13].IsEmpty) {
                        if ($w.VehicleFeet[13] -lt (693 + 60*$i) -or $w.VehicleFeet[13] -gt (700 + 60*$i)) {
                            throw "Volvo lost road contact at t=$age direction=$dir monitor=$i y=$($w.VehicleFeet[13])"
                        }
                        $checked++
                    }
                } finally {
                    $g.Dispose()
                    $bitmap.Dispose()
                }
            }
            Call VehicleOptions EndPaint @($w)
        }
    }
}
if ($checked -lt 100) { throw "Only $checked Volvo poses were tested" }
foreach ($i in 0..1) {
    $ground = $grounds[$i]
    $height = $ground.GetType().GetField('Snow',$flags).GetValue($ground)
    for ($j=0;$j -lt $height.Length;$j++) { $height[$j] = [single]($j / 5.0) }
    $x = [single](900*$i+450)
    $left = Call VehicleOptions FloorAt @($w,$ground,[single]($x-30))
    $right = Call VehicleOptions FloorAt @($w,$ground,[single]($x+30))
    $contact = Call RoadLane AxleFloor @($w,$ground,$x,[single]100,[single]0)
    if ([Math]::Abs($contact - ($left+$right)*0.5) -gt 0.01) {
        throw 'The chassis was not placed between its two tire contacts'
    }
}
"Verified $checked Volvo positions near both taskbar heights and two-axle support on a slope."
