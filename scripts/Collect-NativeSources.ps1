param([string]$OutputDirectory = 'artifacts/native-sources')
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
$taskSources = @(
    @{Name='ffmpeg-74e4393595.tar.gz'; Url='https://codeload.github.com/FFmpeg/FFmpeg/tar.gz/74e4393595'},
    @{Name='mpv-bcde6b93cc.tar.gz'; Url='https://codeload.github.com/mpv-player/mpv/tar.gz/bcde6b93cc'},
    @{Name='mpv-winbuild-7e36e1ea.tar.gz'; Url='https://codeload.github.com/shinchiro/mpv-winbuild-cmake/tar.gz/7e36e1eab5094a642c5a3c1771551f06b5ec3224'}
)
foreach ($taskSource in $taskSources) {
    $taskPath = Join-Path $OutputDirectory $taskSource.Name
    if (-not (Test-Path -LiteralPath $taskPath)) { Invoke-WebRequest $taskSource.Url -OutFile $taskPath }
    Write-Output "$($taskSource.Name): $((Get-Item -LiteralPath $taskPath).Length) bytes"
}
Copy-Item licenses/FFmpeg-build.txt,licenses/mpv-Copyright.txt -Destination $OutputDirectory -Force
Copy-Item docs/SOURCES.md -Destination $OutputDirectory -Force
Get-ChildItem -LiteralPath $OutputDirectory -File | Get-FileHash -Algorithm SHA256 | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $(Split-Path -Leaf $_.Path)" } | Set-Content (Join-Path $OutputDirectory 'SHA256SUMS.txt')
