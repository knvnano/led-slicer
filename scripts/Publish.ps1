param(
    [ValidateSet('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')]
    [string]$Runtime = 'win-x64',
    [string]$FfmpegDirectory = ''
)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskOutput = Join-Path $taskRoot "artifacts/packages/$Runtime"
dotnet publish (Join-Path $taskRoot 'src/LedSlicer.Desktop/LedSlicer.Desktop.csproj') -c Release -r $Runtime --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:UseSharedCompilation=false -o $taskOutput
if ($LASTEXITCODE -ne 0) { throw 'Сборка завершилась с ошибкой.' }
Copy-Item -LiteralPath (Join-Path $taskRoot 'README.md'), (Join-Path $taskRoot 'THIRD_PARTY_NOTICES.md') -Destination $taskOutput -Force
if ($FfmpegDirectory) {
    $taskEngineRoot = (Resolve-Path -LiteralPath $FfmpegDirectory).Path
    $taskToolOutput = Join-Path $taskOutput 'tools'
    New-Item -ItemType Directory -Path $taskToolOutput -Force | Out-Null
    $taskSuffix = if ($Runtime.StartsWith('win-')) { '.exe' } else { '' }
    foreach ($taskName in 'ffmpeg', 'ffprobe') {
        $taskExecutable = Join-Path $taskEngineRoot "bin/$taskName$taskSuffix"
        if (-not (Test-Path -LiteralPath $taskExecutable)) { throw "Не найден $taskExecutable" }
        Copy-Item -LiteralPath $taskExecutable -Destination $taskToolOutput -Force
    }
    foreach ($taskNotice in Get-ChildItem -LiteralPath $taskEngineRoot -File | Where-Object { $_.Name -match 'LICENSE|COPYING|README' }) {
        Copy-Item -LiteralPath $taskNotice.FullName -Destination $taskToolOutput -Force
    }
    'FFmpeg supplied separately for this local build. Provider: https://www.gyan.dev/ffmpeg/builds/ . Consult included FFmpeg license and build configuration before redistribution.' | Set-Content -LiteralPath (Join-Path $taskToolOutput 'ENGINE_NOTICE.txt')
}
if ($Runtime.StartsWith('win-')) {
    $taskArchive = Join-Path $taskRoot "artifacts/LedSlicer-0.1.0-$Runtime.zip"
    Compress-Archive -Path (Join-Path $taskOutput '*') -DestinationPath $taskArchive -Force
} else {
    $taskArchive = Join-Path $taskRoot "artifacts/LedSlicer-0.1.0-$Runtime.tar.gz"
    & tar -czf $taskArchive -C $taskOutput .
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось создать архив.' }
}
Write-Output "Готово: $taskArchive"
