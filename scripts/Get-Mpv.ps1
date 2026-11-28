param()
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitProcess -or $env:PROCESSOR_ARCHITECTURE -eq 'ARM64') {
    throw 'Этот Debug-прототип использует Windows x64 libmpv.'
}
$projectRoot = Split-Path -Parent $PSScriptRoot
$mpvDirectory = Join-Path $projectRoot 'tools/mpv'
$runtimeDirectory = Join-Path $mpvDirectory 'runtime'
$archivePath = Join-Path $mpvDirectory 'mpv-dev.7z'
$downloadUrl = 'https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261111/mpv-dev-x86_64-20261111-git-bcde6b93cc.7z'
$expectedHash = '273C079B11EA5575822F972756F4C9A71149A5C10130353ABEB8586738938452'
New-Item -ItemType Directory -Force $runtimeDirectory | Out-Null
if (-not (Test-Path -LiteralPath $archivePath)) { Invoke-WebRequest $downloadUrl -OutFile $archivePath }
if ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ne $expectedHash) {
    throw 'Контрольная сумма архива libmpv не совпадает. Загрузка не будет распакована.'
}
& tar -xf $archivePath -C $runtimeDirectory
if ($LASTEXITCODE -ne 0) { throw 'Не удалось распаковать libmpv.' }
Write-Host "libmpv подготовлен: $runtimeDirectory. Соберите проект в Debug."
