# Only restore the two GUID-named items from this isolated test run.
param([switch]$FromTemp)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $mode=if($FromTemp){'--cross-drive'}else{'--recycle'}
    $result=& .\build\Tests.exe $mode
    if($LASTEXITCODE -or $result -notmatch '^RESTORE ') { throw 'Move or recycle failed.' }
    $archive=$result.Substring(8)
    $trial=Split-Path -Parent (Split-Path -Parent $archive)
    $name=Split-Path -Leaf $trial
    if ($name -notmatch '^trial-[a-f0-9]{32}$' -or
        (Split-Path -Parent $trial) -ne (Resolve-Path -LiteralPath build).Path -or
        $archive -ne (Join-Path $trial 'shell\糯糯回收站')) { throw 'Unexpected trial path.' }
    $shell=New-Object -ComObject Shell.Application
    $bin=$shell.Namespace(10)
    $base="Nuonuo-$name"
    $items=@($bin.Items() | Where-Object {
        ($_.Name -eq $base -or $_.Name -eq "$base.txt") -and
        $_.ExtendedProperty('System.Recycle.DeletedFrom') -eq $archive
    })
    if ($items.Count -ne 2) {throw 'Expected two items in the Windows Recycle Bin.'}
    foreach ($item in $items) {
        $target=Join-Path $archive $(if($item.IsFolder){$base}else{"$base.txt"})
        if (Test-Path -LiteralPath $target) {throw 'Restore destination already occupied.'}
        $item.InvokeVerb('undelete')
        for ($i=0; $i -lt 50 -and !(Test-Path -LiteralPath $target); $i++) {
            Start-Sleep -Milliseconds 100
        }
        if (!(Test-Path -LiteralPath $target)) {throw 'Restore failed.'}
    }
    if ((Get-Content -LiteralPath (Join-Path $archive "$base.txt") -Raw) -ne 'sample' -or
        (Get-Content -LiteralPath (Join-Path $archive "$base\子目录\1.txt") -Raw) -ne 'sample' -or
        !(Test-Path -LiteralPath (Join-Path $archive "$base\子目录\空文件夹") -PathType Container) -or
        @(Get-ChildItem -LiteralPath (Join-Path $trial 'shell\饭盆') -Force).Count -ne 0) {
        throw 'Restore location or contents incorrect.'
    }
    Write-Output "PASS $mode / Windows recycle and restore / file, nested directory, empty directory / empty food queue"
} finally { Pop-Location }
