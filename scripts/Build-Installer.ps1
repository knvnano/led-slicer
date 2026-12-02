param([Parameter(Mandatory=$true)][string]$PublishDirectory, [string]$Compiler = '')
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskPublish = (Resolve-Path -LiteralPath $PublishDirectory).Path
foreach ($taskRequired in 'LedSlicer.Desktop.exe','coreclr.dll','tools/ffmpeg.exe','tools/ffprobe.exe','tools/libmpv-2.dll') {
    if (-not (Test-Path -LiteralPath (Join-Path $taskPublish $taskRequired))) { throw "Missing release component: $taskRequired" }
}
if (-not $Compiler) {
    foreach ($taskCandidate in @((Join-Path $taskRoot 'tools/inno/compiler/ISCC.exe'), 'C:/Program Files (x86)/Inno Setup 6/ISCC.exe')) {
        if (Test-Path -LiteralPath $taskCandidate) { $Compiler = $taskCandidate; break }
    }
}
if (-not $Compiler) { throw 'Install Inno Setup 6.7.3 or pass -Compiler with the ISCC.exe path.' }
& $Compiler "/DPublishDir=$taskPublish" (Join-Path $taskRoot 'installer/LedSlicer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
