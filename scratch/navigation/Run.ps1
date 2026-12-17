param([ValidatePattern('^[A-Za-z0-9-]+$')][string]$Label='current',[switch]$Foreign,[int]$Runs=1,[switch]$Preview,[switch]$Layout)
$ErrorActionPreference='Stop'
$dir=(Resolve-Path "$PSScriptRoot/../../obj/navigation-$Label").Path
$out=(Get-ChildItem "$dir/bin/x64/Release" -Recurse -Filter TheRichScript.WinUI.exe | Select-Object -First 1).DirectoryName
if ($Layout) {
    $start=[DateTime]::UtcNow
    $p=Start-Process -FilePath "$out/TheRichScript.WinUI.exe" -WorkingDirectory $out -PassThru -Environment @{
        RICHSCRIPT_LAYOUT='1'
        RICHSCRIPT_PREVIEW='0'
        BENCH_FX='0'
    }
    if (!$p.WaitForExit(150000)) { throw 'Layout tests did not finish in 150s' }
    $log="$out/layout.log"
    if ($p.ExitCode -ne 0 -or !(Test-Path $log) -or (Get-Item $log).LastWriteTimeUtc -lt $start) {
        throw "Layout test failed, exit code $($p.ExitCode)"
    }
    Get-Content $log
    if ((Get-Content $log -Tail 1) -ne 'Done, 0 issues, 0 writes') {
        if ((Test-Path "$out/timings.json") -and (Get-Item "$out/timings.json").LastWriteTimeUtc -ge $start) {
            Get-Content "$out/timings.json" -Head 6
        }
        throw 'Check layout.log for spacing or navigation failures'
    }
    return
}
if ($Preview) {
    Start-Process -FilePath "$out/TheRichScript.WinUI.exe" -WorkingDirectory $out -Environment @{RICHSCRIPT_PREVIEW='1';BENCH_FX='0'}
    return
}
$env:BENCH_FX=if ($Foreign) {'1'} else {'0'}
foreach ($i in 1..$Runs) {
    $start=[DateTime]::UtcNow
    $p=Start-Process -FilePath "$out/TheRichScript.WinUI.exe" -WorkingDirectory $out -PassThru
    if (!$p.WaitForExit(65000)) { throw 'No benchmark completion in 65s' }
    if ($p.ExitCode -ne 0 -or !(Test-Path "$out/timings.json") -or (Get-Item "$out/timings.json").LastWriteTimeUtc -lt $start) {throw "Benchmark failed, exit code $($p.ExitCode)"}
    if (Test-Path "$out/TestProfile/crash.log") {Get-Content "$out/TestProfile/crash.log" -Tail 12; throw 'Check crash log'}
    $data=Get-Content "$out/timings.json" -Raw | ConvertFrom-Json
    $data | Select-Object -ExcludeProperty samples,calibration | Format-List
    $expected=if ($Foreign) {4} else {39}
    if (!$data.animations -or $data.samples.Count -ne $expected -or ($data.samples | Where-Object {$_.actual -ne ($_.page+'Page') -or $_.loaded -lt 0 -or $_.frames.Count -lt 1})) {throw 'Incomplete frame or page data'}
    Copy-Item "$out/timings.json" "$dir/run-$env:BENCH_FX-$i.json" -Force
}
