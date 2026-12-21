param([switch]$Test, [switch]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Requires .NET Framework 4.8 for Windows x64.' }
    New-Item -ItemType Directory -Path dist -Force | Out-Null
    $common = @('/nologo','/utf8output','/optimize+','/platform:x64','/codepage:65001','/warnaserror+',
        '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/win32manifest:src/Nuonuo.manifest',
        '/win32icon:assets/nuonuo.ico')
    $common += Get-ChildItem -LiteralPath assets -File -Filter '*.png' | ForEach-Object {
        "/resource:$($_.FullName),$($_.Name)"
    }
    $movies = @(Get-ChildItem -LiteralPath assets/videos -File -Filter '*.mp4')
    if ($movies.Count -ne 3) { throw 'Expected three bundled clips in assets/videos.' }
    $common += $movies | ForEach-Object { "/resource:$($_.FullName),Games.$($_.Name)" }
    $common += (Get-ChildItem -LiteralPath src -Filter '*.cs' -File).FullName
    if ($Preview) {
        New-Item -ItemType Directory -Path build -Force | Out-Null
        & $compiler /target:exe /main:Nuonuo.Preview /out:build/Preview.exe @common '.\tools\Preview.cs'
        if ($LASTEXITCODE) { throw 'Preview build failed.' }
        & .\build\Preview.exe
        if ($LASTEXITCODE) { throw 'Preview render failed.' }
        & node .\tools\preview.js
        if ($LASTEXITCODE) { throw 'Preview encoding failed.' }
    }
    if ($Test) {
        New-Item -ItemType Directory -Path build -Force | Out-Null
        $testSources = (Get-ChildItem -LiteralPath tests -Filter '*.cs' -File).FullName
        & $compiler /target:exe /main:Nuonuo.Tests /out:build/Tests.exe @common @testSources
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        & .\build\Tests.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
    & $compiler /target:winexe /out:dist/Nuonuo.exe @common
    if ($LASTEXITCODE) { throw 'Build failed.' }
    Get-Item -LiteralPath dist/Nuonuo.exe | Select-Object FullName,Length
} finally {
    Pop-Location
}
