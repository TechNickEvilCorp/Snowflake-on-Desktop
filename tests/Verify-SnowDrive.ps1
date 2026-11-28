param([string]$Executable = "$PSScriptRoot/../QuietSnow-v2.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path)
$flags = [Reflection.BindingFlags]'Public,NonPublic,Instance,Static'
$worldType = $asm.GetType('WinterDesktop.World')
$screenType = $asm.GetType('WinterDesktop.ScreenArea')
$prefsType = $asm.GetType('WinterDesktop.Preferences')
$world = [Activator]::CreateInstance($worldType,@([int]42))
$screens = [Activator]::CreateInstance([Collections.Generic.List``1].MakeGenericType($screenType))
foreach ($i in 0..1) {
    $r = [Drawing.Rectangle]::new($i*900,0,900,700)
    $screens.Add($screenType.GetConstructors($flags)[0].Invoke(@("screen$i",$r,$r)))
}
[void]$worldType.GetMethod('SetScreens',$flags).Invoke($world,@(,$screens))
$covers = $worldType.GetField('WindowCovers',$flags).GetValue($world)
$covers.Add([Drawing.Rectangle]::new(0,550,900,150))
$drive = $worldType.GetField('SnowDrive',$flags).GetValue($world)
$type = $drive.GetType()
$start = $type.GetMethod('Start',$flags)
if (!$start.Invoke($drive,@($world,$true,[Drawing.Point]::new(190,650)))) { throw 'Demo failed to select the available monitor' }
$surface = $type.GetField('ground',$flags).GetValue($drive)
$surfaceType = $surface.GetType()
if ($surfaceType.GetField('Bounds',$flags).GetValue($surface).Left -ne 900) { throw 'Demo started behind a window' }
if ($start.Invoke($drive,@($world,$true,[Drawing.Point]::Empty))) { throw 'A duplicate demo started' }
$snow = $surfaceType.GetField('Snow',$flags).GetValue($surface)
$massBefore = ($snow | Measure-Object -Sum).Sum
$phases = [Collections.Generic.HashSet[string]]::new()
$step = $type.GetMethod('Step',$flags)
$paint = $type.GetMethod('Draw',$flags)
$phase = $type.GetField('phase',$flags)
$ground = $type.GetField('ground',$flags)
$bitmap = [Drawing.Bitmap]::new(1800,730)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
try {
    for ($i=0; $i -lt 2100 -and $null -ne $ground.GetValue($drive); $i++) {
        [void]$step.Invoke($drive,@($world,[single](1/60)))
        if ($phases.Add($phase.GetValue($drive).ToString())) { [void]$paint.Invoke($drive,@($graphics,$world)) }
    }
} finally {
    $graphics.Dispose()
    $bitmap.Dispose()
}
foreach ($name in 'Driving','Spinning','Calling','Approach','Towing') {
    if (!$phases.Contains($name)) { throw "Demo skipped $name. Visited $($phases -join ', ')." }
}
if ($ground.GetValue($drive)) { throw 'Demo never completed' }
if (($snow | Measure-Object -Sum).Sum -ge $massBefore) { throw 'Tires did not compress real snow' }
$prefs = [Activator]::CreateInstance($prefsType,$true)
$read = $prefsType.GetMethod('ReadExtra',$flags)
[void]$read.Invoke($prefs,@('display:screen1=2'))
$draft = $prefsType.GetMethod('Copy',$flags).Invoke($prefs,@())
[void]$read.Invoke($draft,@('display:screen1=1'))
if ($prefsType.GetMethod('DisplayMask',$flags).Invoke($prefs,@('screen1')) -ne 2) { throw 'Editing the draft changed the live display settings' }
if ($prefsType.GetMethod('ExtraText',$flags).Invoke($draft,@()) -notmatch 'display:screen1=1') { throw 'Display settings did not serialize' }
'Passed monitor selection, three axle sampling states, self-recovery, towing, track compression and display preferences.'
