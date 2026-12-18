param(
    [ValidateSet('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')]
    [string]$Runtime = 'win-x64',
    [string]$FfmpegDirectory = '',
    [string]$MpvDirectory = ''
)
$ErrorActionPreference = 'Stop'
$taskVersion = '0.3.1'
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskStamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$taskOutput = Join-Path $taskRoot "artifacts/packages/$Runtime-$taskStamp"
if ($MpvDirectory -and $Runtime -ne 'win-x64') { throw 'Подготовленная библиотека libmpv предназначена для win-x64.' }
if ($Runtime -eq 'win-x64' -and -not $MpvDirectory) { $MpvDirectory = Join-Path $taskRoot 'tools/mpv/runtime' }
if ($Runtime -eq 'win-x64' -and -not (Test-Path -LiteralPath (Join-Path $MpvDirectory 'libmpv-2.dll'))) {
    throw 'Не найден libmpv-2.dll. Сначала выполните scripts/Get-Mpv.ps1.'
}
dotnet publish (Join-Path $taskRoot 'src/LedSlicer.Desktop/LedSlicer.Desktop.csproj') -c Release -r $Runtime --self-contained true '-p:PublishSingleFile=false' '-p:PublishTrimmed=false' '-p:UseSharedCompilation=false' -o $taskOutput
if ($LASTEXITCODE -ne 0) { throw 'Сборка завершилась с ошибкой.' }
Copy-Item -LiteralPath (Join-Path $taskRoot 'README.md'), (Join-Path $taskRoot 'THIRD_PARTY_NOTICES.md') -Destination $taskOutput -Force
foreach ($taskDocument in 'README.ru.md','LICENSE','CHANGELOG.md') {
    if (Test-Path -LiteralPath (Join-Path $taskRoot $taskDocument)) { Copy-Item -LiteralPath (Join-Path $taskRoot $taskDocument) -Destination $taskOutput -Force }
}
if (Test-Path -LiteralPath (Join-Path $taskRoot 'licenses')) { Copy-Item -LiteralPath (Join-Path $taskRoot 'licenses') -Destination $taskOutput -Recurse -Force }
if (Test-Path -LiteralPath (Join-Path $taskRoot 'docs')) { Copy-Item -LiteralPath (Join-Path $taskRoot 'docs') -Destination $taskOutput -Recurse -Force }
if ($MpvDirectory) {
    $taskMpvOutput = Join-Path $taskOutput 'tools'
    New-Item -ItemType Directory -Path $taskMpvOutput -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $MpvDirectory 'libmpv-2.dll') -Destination $taskMpvOutput
}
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
    $taskArchive = Join-Path $taskRoot "artifacts/LedSlicer-$taskVersion-$Runtime-$taskStamp.zip"
    Compress-Archive -Path (Join-Path $taskOutput '*') -DestinationPath $taskArchive -Force
} else {
    $taskArchive = Join-Path $taskRoot "artifacts/LedSlicer-$taskVersion-$Runtime-$taskStamp.tar.gz"
    & tar -czf $taskArchive -C $taskOutput .
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось создать архив.' }
}
Write-Output "Готово: $taskArchive"
