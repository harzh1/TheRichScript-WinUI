param([ValidatePattern('^[A-Za-z0-9-]+$')][string]$Label='current')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$dest=Join-Path $root "obj/navigation-$Label"
New-Item -Force -ItemType Directory -Path $dest | Out-Null
foreach ($name in 'Assets','Controls','Converters','Dialogs','Helpers','Models','Properties','Services','Styles','ViewModels','Views') {
    Copy-Item -LiteralPath "$root/$name" -Destination $dest -Recurse -Force
}
Get-ChildItem -Path "$root/*" -File -Include '*.cs','*.xaml','*.csproj','*.manifest','*.appxmanifest' | Copy-Item -Destination $dest -Force
function Set-BenchmarkSource($path,$original,$replacement) {
    $s=Get-Content -LiteralPath "$dest/$path" -Raw
    if (!$s.Contains($original)) { throw "Hook missing in $path" }
    Set-Content -LiteralPath "$dest/$path" -Value ($s.Replace($original,$replacement)) -Encoding utf8
}
Set-BenchmarkSource 'Services/AppStorageHelper.cs' 'Path.Combine(baseFolder, "TheRichScript")' 'Path.Combine(AppContext.BaseDirectory, "TestProfile")'
Set-BenchmarkSource 'Services/IApiService.cs' '_httpClient = new HttpClient' '_httpClient = new HttpClient(new BenchmarkApi())'
Set-BenchmarkSource 'Services/IFxRateService.cs' 'new HttpClient {' 'new HttpClient(new BenchmarkApi()) {'
Set-BenchmarkSource 'Services/IFxRateService.cs' 'var tasks = fromCurrencies' 'if (Interlocked.Increment(ref BenchmarkApi.Preloads) > 25) await Task.Delay(Timeout.Infinite); var tasks = fromCurrencies'
Set-BenchmarkSource 'Views/ShellPage.xaml.cs' 'navService.Navigated += NavService_Navigated;' 'navService.Navigated += NavService_Navigated; RunBenchmark();'
Copy-Item "$PSScriptRoot/Probe.cs.txt" "$dest/Probe.cs" -Force
Push-Location $dest
try {
    dotnet build -c Release -p:Platform=x64 -p:WindowsPackageType=None -p:EnableMsixTooling=false -p:NuGetAudit=false -p:RestoreIgnoreFailedSources=true -v:q *> build.log
    if ($LASTEXITCODE -ne 0) { Get-Content build.log -Tail 15; throw 'Build failed' }
    $out=(Get-ChildItem bin/x64/Release -Recurse -Filter TheRichScript.WinUI.exe | Select-Object -First 1).DirectoryName
    New-Item -Force -ItemType Directory -Path "$out/TestProfile" | Out-Null
    Set-Content -Path "$out/TestProfile/session.json" -Value '{"Token":"synthetic","User":{"firstName":"Test","currency":"INR"}}'
    Set-Content -Path "$out/TestProfile/appsettings.json" -Value '{"ApiBaseUrl":"http://127.0.0.1/api","PreferredCurrency":"INR"}'
    Get-Content build.log -Tail 4
    Write-Output "$out/TheRichScript.WinUI.exe"
} finally { Pop-Location }
