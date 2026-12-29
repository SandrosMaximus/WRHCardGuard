[CmdletBinding()]
param(
    [string] $RetubedDir = 'E:\Games\RETUBED',
    [ValidateRange(0, 65534)][int] $Revision = 0
)
$ErrorActionPreference = 'Stop'
$version = '1.0.0'
$managed = Join-Path $RetubedDir 'recompdata\game\RETUBED_Data\Managed'
$core = Join-Path $RetubedDir 'recompdata\mods\BepInEx\core'
$runtime = Join-Path $RetubedDir 'app\dotnet'
$compiler = Join-Path $RetubedDir 'app\tools\roslyn\tasks\net6.0\bincore\csc.dll'
$obj = Join-Path $PSScriptRoot 'obj'
$dist = Join-Path $PSScriptRoot 'dist'
$suffix = ''
if ($Revision) {
    $suffix = "-r$Revision"
    $dist = Join-Path $dist "local-r$Revision"
}
New-Item -ItemType Directory -Path $obj,$dist -Force | Out-Null
$metadata = Join-Path $obj 'BuildInfo.cs'
@"
[assembly: System.Reflection.AssemblyVersion("$version.$Revision")]
[assembly: System.Reflection.AssemblyInformationalVersion("$version$suffix")]
internal static class BuildInfo
{
    internal const string PluginVersion = "$version";
    internal const string Version = "$version$suffix";
}
"@ | Set-Content -LiteralPath $metadata -Encoding UTF8
$dll = Join-Path $obj 'WRHCardGuard.dll'
$rsp = Join-Path $obj 'compiler.rsp'
@(
    '-nologo'
    '-nostdlib+'
    '-target:library'
    '-langversion:9.0'
    '-optimize+'
    '-deterministic+'
    '-warnaserror+'
    '-nowarn:CS1701,CS1702'
    ('-out:"' + $dll + '"')
    Get-ChildItem -LiteralPath $managed -Filter '*.dll' | ForEach-Object { '-r:"' + $_.FullName + '"' }
    'BepInEx.dll','0Harmony.dll' | ForEach-Object { '-r:"' + (Join-Path $core $_) + '"' }
    Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object { '"' + $_.FullName + '"' }
    '"' + $metadata + '"'
) | Set-Content -LiteralPath $rsp -Encoding UTF8
$env:DOTNET_ROOT = $runtime
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_ROLL_FORWARD = 'Major'
& (Join-Path $runtime 'dotnet.exe') $compiler '-noconfig' "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)" }
Copy-Item -LiteralPath $dll -Destination $dist -Force
Get-FileHash -LiteralPath (Join-Path $dist 'WRHCardGuard.dll')
