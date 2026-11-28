param([string]$OutputPath)
$ErrorActionPreference = 'Stop'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) {
    throw 'Install Visual Studio 2022 or later with the .NET desktop build tools.'
}
$installation = & $vswhere -latest -version '[17.0,)' -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$installation) {
    throw 'Visual Studio with MSBuild was not found.'
}
$compiler = Join-Path $installation 'MSBuild\Current\Bin\Roslyn\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    throw 'Install the C# compiler through the .NET desktop build tools workload.'
}
$destination = if ($OutputPath) { [IO.Path]::GetFullPath($OutputPath) } else {
    Join-Path (Split-Path $PSScriptRoot) 'QuietSnow-v2.exe'
}
$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName)
$assets = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Resources') -File | ForEach-Object {
    "/resource:$($_.FullName),$($_.Name)"
})
$icon = Join-Path $PSScriptRoot 'App.ico'
& $compiler /nologo /target:winexe /optimize+ /unsafe "/out:$destination" "/win32icon:$icon" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Core.dll /reference:System.Net.Http.dll /reference:System.Runtime.Serialization.dll @sources @assets
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
$destination
