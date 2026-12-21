$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$exe = Get-Item -LiteralPath (Join-Path $dist 'Nuonuo.exe')
$version = 'v' + ([version]$exe.VersionInfo.FileVersion).ToString(3)
$guide = Get-Item -LiteralPath (Join-Path $dist "$version\使用说明.txt")
$release = Join-Path $dist "Nuonuo-$version-win-x64.zip"
if (Test-Path -LiteralPath $release) { throw "Package already exists: $release" }

# Stage just these two files and verify the extracted bytes before publishing.
$work = Join-Path $root ('build\package-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$pending = Join-Path $work 'package.zip'
$check = Join-Path $work 'check'
$files = @($exe, $guide)
$zip = [IO.Compression.ZipFile]::Open($pending, [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
try {
    foreach ($item in $files) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $item.FullName, $item.Name) | Out-Null
    }
} finally {
    $zip.Dispose()
}
[IO.Compression.ZipFile]::ExtractToDirectory($pending, $check, [Text.Encoding]::UTF8)
if (@(Get-ChildItem -LiteralPath $check -Recurse -Force).Count -ne $files.Count) { throw 'Unexpected package contents.' }
foreach ($item in $files) {
    $copy = Join-Path $check $item.Name
    $sha = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
    if ((Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash -ne $sha) { throw "Hash mismatch: $copy" }
    Write-Output "PASS $($item.Name) SHA256 $sha"
    Remove-Item -LiteralPath $copy
}
[IO.File]::Move($pending, $release)
[IO.Directory]::Delete($check)
[IO.Directory]::Delete($work)
Get-Item -LiteralPath $release | Select-Object FullName,Length
