$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$temp = Join-Path ([IO.Path]::GetTempPath()) ("DeskToDoTest-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    $probe = Join-Path $temp 'OpenProbe.exe'
    & $compiler /nologo /target:winexe "/out:$probe" (Join-Path $PSScriptRoot 'OpenProbe.cs')
    if ($LASTEXITCODE) { throw "Probe build failed" }
    foreach ($variant in 'OLD','FREE','BATCH_PREVIEW') {
        $source = if ($variant -eq 'OLD') { 'V0.0.2/src' } else { 'src' }
        $files = @(Get-ChildItem -LiteralPath (Join-Path $root $source) -Recurse -File -Filter '*.cs')
        $exe = Join-Path $temp "$variant.exe"
        & $compiler /nologo /codepage:65001 /optimize+ /main:DeskToDo.Regression "/out:$exe" "/define:$variant" /r:System.Runtime.Serialization.dll /r:System.Xml.dll $files.FullName (Join-Path $PSScriptRoot 'Regression.cs')
        if ($LASTEXITCODE) { throw "Compile failed: $variant" }
    }
    foreach ($variant in 'OLD','FREE','OLD','FREE','OLD','FREE') {
        Write-Host "$variant " -NoNewline
        & (Join-Path $temp "$variant.exe") (Join-Path $temp 'benchmark')
        if ($LASTEXITCODE) { throw "Benchmark failed: $variant" }
    }
    foreach ($step in 'OLD','FREE','OLD','BATCH_PREVIEW') {
        & (Join-Path $temp "$step.exe") $temp
        if ($LASTEXITCODE) { throw "Test failed: $step" }
    }
} finally {
    if ((Split-Path -Leaf $temp) -match '^DeskToDoTest-[a-f0-9]{32}$' -and
        (Split-Path -Parent $temp) -eq [IO.Path]::GetTempPath().TrimEnd('\')) {
        Remove-Item -LiteralPath $temp -Recurse -Force
    }
}
