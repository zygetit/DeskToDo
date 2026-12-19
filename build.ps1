param([string]$OutputDirectory, [switch]$BatchPreview)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework compiler is missing.'
}

if ($BatchPreview -and !$OutputDirectory) { throw 'Specify a separate preview output directory.' }
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $PSScriptRoot 'dist'
}
$outputDirectoryFullPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
New-Item -ItemType Directory -Path $outputDirectoryFullPath -Force | Out-Null
$output = Join-Path $outputDirectoryFullPath $(if ($BatchPreview) { 'DeskToDo.Preview.exe' } else { 'DeskToDo.exe' })
$manifest = Join-Path $PSScriptRoot 'src/app.manifest'
$sources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Recurse -Filter '*.cs' -File

$compilerArgs = @(
    '/nologo'
    '/target:winexe'
    '/platform:anycpu'
    '/optimize+'
    '/codepage:65001'
    '/reference:System.Runtime.Serialization.dll'
    '/reference:System.Xml.dll'
    "/win32manifest:$manifest"
    "/out:$output"
) + $sources.FullName

if ($BatchPreview) { $compilerArgs += '/define:BATCH_PREVIEW' }
& $compiler @compilerArgs
if ($LASTEXITCODE -ne 0) {
    throw 'DeskToDo build failed.'
}
Write-Output $output
