param([string]$Executable = "$PSScriptRoot/../QuietSnow-v2.exe")

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$worldType = $assembly.GetType('WinterDesktop.World')
$screenType = $assembly.GetType('WinterDesktop.ScreenArea')
function Call($class, $method, [object[]]$arguments) {
    $m = $assembly.GetType("WinterDesktop.$class").GetMethod($method,$flags)
    try {
        if ($m.ReturnType -eq [void]) { [void]$m.Invoke($null,$arguments) }
        else { $m.Invoke($null,$arguments) }
    } catch { throw "$class.$method ($($arguments.Count)/$($m.GetParameters().Count)): $_" }
}
function Time($w, [double]$t) {
    [void]$worldType.GetField('time',$flags).SetValue($w,$t)
}
function World {
    $w = [Activator]::CreateInstance($worldType,@([int]19))
    $w.VehicleInteractive = $true
    $w.IncidentFrequency = 2
    $screens = [Activator]::CreateInstance([System.Collections.Generic.List``1].MakeGenericType($screenType))
    foreach ($i in 0..1) {
        $r = [Drawing.Rectangle]::new(960*$i,0,960,740)
        $screens.Add($screenType.GetConstructors($flags)[0].Invoke(@("test$i",$r,$r)))
    }
    [void]$worldType.GetMethod('SetScreens',$flags).Invoke($w,@(,$screens))
    Time $w 10
    $w
}
function RenderGolf($w, [single]$dir) {
    Call 'VehicleOptions' 'BeginPaint' @($w)
    foreach ($ground in (Grounds $w)) {
        Call 'RoadTraffic' 'DrawGolfTraffic' @($g,$ground,$w,$dir,[single]2820,[int]2,[single]-150,[single]2070)
    }
}
function Grounds($w) {
    foreach ($plow in $worldType.GetField('Plows',$flags).GetValue($w)) {
        $plow.GetType().GetField('Ground',$flags).GetValue($plow)
    }
}
function Check($condition, $message) {
    if (!$condition) { throw $message }
}
$b = [Drawing.Bitmap]::new(1920,780)
$g = [Drawing.Graphics]::FromImage($b)
foreach ($dir in @(1,-1)) {
    $w = World
    RenderGolf $w $dir
    $pair = $worldType.GetField('GolfTrafficTow',$flags).GetValue($w)
    Check ($null -ne $pair) 'Automatic convoy was not registered'
    $golf = $w.VehicleCenters[12]
    $volvo = $w.VehicleCenters[13]
    Check (!$w.VehicleHits[12].IsEmpty -and !$w.VehicleHits[13].IsEmpty -and [math]::Abs($volvo-$golf-126*$dir) -lt 1) 'Missing or misplaced body'
    $hit = [Drawing.PointF]::new($volvo,$w.VehicleFeet[13]-20)
    Check (Call 'VehicleOptions' 'TryPress' @($w,$hit)) 'Volvo rejected input'
    $w.VehicleButtonDown = $true
    Time $w 10.25
    $g.Clear([Drawing.Color]::Transparent)
    RenderGolf $w $dir
    $assembly.GetType('WinterDesktop.VehicleOptions').GetField('drawingRescue',$flags).SetValue($null,$true)
    Call 'WinterMotion' 'PaintBrake' @($g,$w)
    $pixelCount = 0
    foreach ($px in (([int]($golf+23*$dir)-25)..([int]($golf+23*$dir)+25))) {
        foreach ($py in (([int]$w.VehicleFeet[13]-32)..([int]$w.VehicleFeet[13]-13))) {
            if ($b.GetPixel($px,$py).A -gt 32) { $pixelCount++ }
        }
    }
    Check ($pixelCount -gt 90) "Golf disappeared while Volvo braked ($pixelCount pixels at $golf / $($w.VehicleFeet[13]))"
    Time $w 10.5
    Call 'WinterMotion' 'PollBrake' @($w) | Out-Null
    Check ($w.RecoveryStage -eq 4 -and $w.ManualCar -eq 12 -and $w.DispatchVehicle -eq 13) 'Convoy did not transition together'
    Check ($w.IncidentKind -eq 2 -and !$w.DispatchBroken) 'Tow order lost the original breakdown or the hold type'
    Check ([math]::Abs($w.ManualX - ($golf+30.315*$dir)) -lt 1) 'Golf jumped to another position'
    RenderGolf $w $dir
    Check ($w.VehicleHits[12].IsEmpty -and $w.VehicleHits[13].IsEmpty) 'Base traffic duplicated the recovery'
    Check (!(Call 'VehicleOptions' 'RecoveryExpired' @($w,[double]30))) 'Convoy expired prematurely'
}
$w = World
$w.IncidentKind = 2
Call 'VehicleOptions' 'StartRescueAt' @($w,[int]12,[single]340,[single]739,[single]1,$null,$null,$null)
Call 'WinterMotion' 'RegisterAssist' @($w,(Grounds $w)[0],[int]13,[single]825,[single]739,[single]1,[single]699)
Call 'TowRecovery' 'Interrupt' @($w,$true)
Check ($w.ManualCar -eq 12 -and $w.ManualX -eq 699 -and $w.DispatchX -eq 825 -and $w.DispatchBroken) 'Manual Volvo recovery teleported the Golf or lost the double-click'
$w = World
$w.IncidentKind = 1
Call 'VehicleOptions' 'StartRescueAt' @($w,[int]28,[single]310,[single]739,[single]1,$null,$null,$null)
RenderGolf $w 1
$x = $w.VehicleCenters[13]
Call 'VehicleOptions' 'TryPress' @($w,[Drawing.PointF]::new($x,$w.VehicleFeet[13]-20)) | Out-Null
$w.VehicleButtonDown = $true
Time $w 10.5
Call 'WinterMotion' 'PollBrake' @($w) | Out-Null
$scenes = $worldType.GetField('ConcurrentScenes',$flags).GetValue($w)
Check ($w.ManualCar -eq 28 -and $scenes.Count -eq 1 -and $scenes[0].ManualCar -eq 12 -and $scenes[0].DispatchVehicle -eq 13) 'Existing unrelated recovery was overwritten'
$w = World
$w.IncidentKind = 1
Call 'VehicleOptions' 'StartRescueAt' @($w,[int]7,[single]340,[single]739,[single]1,$null,$null,$null)
for ($i = 0; $i -lt 3; $i++) {
    $old = $w.ManualSince
    Time $w ($old + 2)
    Call 'VehicleOptions' 'BeginPaint' @($w)
    $assembly.GetType('WinterDesktop.VehicleOptions').GetField('drawingRescue',$flags).SetValue($null,$true)
    Call 'VehicleOptions' 'DrawRescue' @($g,$w,(Grounds $w)[0])
    $hit = [Drawing.PointF]::new($w.VehicleCenters[7],$w.VehicleFeet[7]-20)
    Check (Call 'VehicleOptions' 'TryPress' @($w,$hit)) 'Subaru refused another hold'
    $w.VehicleButtonDown = $true
    Time $w ($old + 2.49)
    Call 'WinterMotion' 'PollBrake' @($w) | Out-Null
    Check ($w.ManualSince -gt $old -and $w.ManualCar -eq 7 -and $w.IncidentKind -eq 1) 'Subaru did not restart the same recovery'
    $w.VehicleButtonDown = $false
}
$w = World
$w.IncidentKind = 2
Call 'VehicleOptions' 'StartRescueAt' @($w,[int]13,[single]340,[single]739,[single]1,$null,$null,$null)
for ($i = 0; $i -lt 3; $i++) {
    $old = $w.ManualSince
    Time $w ($old + 9)
    Call 'VehicleOptions' 'BeginPaint' @($w)
    $assembly.GetType('WinterDesktop.VehicleOptions').GetField('drawingRescue',$flags).SetValue($null,$true)
    Call 'VehicleOptions' 'DrawRescue' @($g,$w,(Grounds $w)[0])
    $hit = [Drawing.PointF]::new($w.VehicleCenters[13],$w.VehicleFeet[13]-20)
    Check (Call 'VehicleOptions' 'TryPress' @($w,$hit)) 'Volvo refused another click'
    Time $w ($old + 9.15)
    Check (Call 'VehicleOptions' 'TryPress' @($w,$hit)) 'Volvo refused another double click'
    Check ($w.ManualSince -gt $old -and $w.ManualCar -eq 13 -and $w.IncidentKind -eq 2) 'Volvo did not restart the same breakdown'
}
$g.Dispose()
$b.Dispose()
'Passed towing in both directions, concurrent recovery, and three repeat gestures each on the same Subaru and Volvo.'
