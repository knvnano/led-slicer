param([switch]$Execute)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot)).TrimEnd('\')
$taskPrefix = $taskRoot + [IO.Path]::DirectorySeparatorChar
$taskRelease = Join-Path $taskRoot 'artifacts/releases'
$taskManifest = Join-Path $taskRelease 'SHA256SUMS.txt'
if (-not (Test-Path -LiteralPath $taskManifest)) { throw 'Current release checksums were not found; cleanup stopped.' }
foreach ($taskLine in Get-Content -LiteralPath $taskManifest) {
    if ($taskLine -notmatch '^([0-9a-f]{64})\s+([^/\\]+)$') { throw 'Invalid release manifest.' }
    $taskHash = $Matches[1]; $taskFile = Join-Path $taskRelease $Matches[2]
    if ((Get-FileHash -LiteralPath $taskFile -Algorithm SHA256).Hash -ne $taskHash) { throw "Release integrity check failed: $taskFile" }
}
$taskTracked = @(git -C $taskRoot ls-files | ForEach-Object { [IO.Path]::GetFullPath((Join-Path $taskRoot $_)) })
if ($LASTEXITCODE -ne 0) { throw 'Could not verify tracked source files.' }
$taskTargets = [Collections.Generic.List[string]]::new()
Get-ChildItem -LiteralPath (Join-Path $taskRoot 'artifacts') -Force | Where-Object Name -ne 'releases' | ForEach-Object { $taskTargets.Add($_.FullName) }
foreach ($taskArea in 'src','tests') {
    foreach ($taskProject in Get-ChildItem -LiteralPath (Join-Path $taskRoot $taskArea) -Directory) {
        $taskBin = Join-Path $taskProject.FullName 'bin'
        if (Test-Path -LiteralPath $taskBin) { $taskTargets.Add($taskBin) }
    }
}
foreach ($taskCache in 'tools/ffmpeg.zip','tools/mpv/mpv-dev.7z','tools/inno/setup.exe') {
    $taskPath = Join-Path $taskRoot $taskCache
    if (Test-Path -LiteralPath $taskPath) { $taskTargets.Add($taskPath) }
}
$taskActive = @(Get-Process LedSlicer.Desktop -ErrorAction SilentlyContinue | ForEach-Object { $_.Path } | Where-Object { $_ })
$taskPlan = foreach ($taskTarget in $taskTargets) {
    $taskAbsolute = [IO.Path]::GetFullPath($taskTarget).TrimEnd('\')
    $taskChildPrefix = $taskAbsolute + [IO.Path]::DirectorySeparatorChar
    if (-not $taskAbsolute.StartsWith($taskPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw "Target outside workspace: $taskAbsolute" }
    if ($taskAbsolute -eq $taskRelease -or $taskAbsolute.StartsWith($taskRelease+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Refusing to delete the current release.' }
    if (@($taskTracked | Where-Object { $_ -eq $taskAbsolute -or $_.StartsWith($taskChildPrefix,[StringComparison]::OrdinalIgnoreCase) }).Count) { throw "Tracked source inside target: $taskAbsolute" }
    if (@($taskActive | Where-Object { $_ -eq $taskAbsolute -or $_.StartsWith($taskChildPrefix,[StringComparison]::OrdinalIgnoreCase) }).Count) { throw "Running application inside target: $taskAbsolute" }
    $taskItem = Get-Item -LiteralPath $taskAbsolute -Force
    if ($taskItem.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked target requires manual review: $taskAbsolute" }
    $taskFiles = if ($taskItem.PSIsContainer) { @(Get-ChildItem -LiteralPath $taskAbsolute -Recurse -File -Force) } else { @($taskItem) }
    if ($taskItem.PSIsContainer -and @(Get-ChildItem -LiteralPath $taskAbsolute -Recurse -Directory -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) { throw "Linked directory inside target: $taskAbsolute" }
    [PSCustomObject]@{Path=$taskAbsolute;Bytes=[long](($taskFiles | Measure-Object Length -Sum).Sum);Files=$taskFiles.Count}
}
$taskTotal = [long](($taskPlan | Measure-Object Bytes -Sum).Sum)
Write-Output ("Cleanup plan: {0} targets, {1:N2} GiB. Current release, source, SDK metadata and IDE settings retained." -f @($taskPlan).Count,($taskTotal/1GB))
if (-not $Execute) { $taskPlan | Select-Object Path,Bytes,Files; return }
$taskFreeBefore = (Get-PSDrive C).Free
$taskRemoved = [Collections.Generic.List[object]]::new(); $taskFailures = [Collections.Generic.List[object]]::new()
foreach ($taskEntry in $taskPlan) {
    try { Remove-Item -LiteralPath $taskEntry.Path -Recurse -Force -ErrorAction Stop; $taskRemoved.Add($taskEntry) }
    catch { $taskFailures.Add([PSCustomObject]@{Path=$taskEntry.Path;Error=$_.Exception.Message}) }
}
$taskRemovedBytes = [long](($taskRemoved | Measure-Object Bytes -Sum).Sum)
$taskReport = [PSCustomObject]@{Date=[DateTimeOffset]::Now;RemovedBytes=$taskRemovedBytes;RemovedGiB=[math]::Round($taskRemovedBytes/1GB,3);FreeBefore=$taskFreeBefore;FreeAfter=(Get-PSDrive C).Free;Removed=@($taskRemoved.ToArray());Failures=@($taskFailures.ToArray());RetainedRelease=$taskRelease}
$taskReportName = 'cleanup-report-' + (Get-Date -Format 'yyyy-MM-dd') + '.json'
$taskReport | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $taskRelease $taskReportName) -Encoding utf8
Write-Output ("Removed {0:N2} GiB; failures: {1}." -f ($taskRemovedBytes/1GB),$taskFailures.Count)
if ($taskFailures.Count) { $taskFailures | Format-List }
