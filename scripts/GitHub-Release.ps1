param(
    [ValidateSet('Inspect','CreateRepository','Publish')][string]$Action = 'Inspect',
    [string]$Repository = 'knvnano/led-slicer',
    [string]$Version = '0.2.0',
    [string]$NotesFile = '',
    [string[]]$Assets = @()
)
$ErrorActionPreference = 'Stop'
# Use Git Credential Manager; never persist or print access tokens.
$env:GIT_TERMINAL_PROMPT = '0'; $env:GCM_INTERACTIVE = 'never'
$taskCredential = @{}
"protocol=https`nhost=github.com`nusername=$($Repository.Split('/')[0])`n`n" | git credential fill | ForEach-Object {
    $taskPair = $_ -split '=', 2
    if ($taskPair.Length -eq 2) { $taskCredential[$taskPair[0]] = $taskPair[1] }
}
if (-not $taskCredential['password']) { throw 'Sign in to GitHub with Git Credential Manager first.' }
$taskHeaders = @{ Authorization = "Bearer $($taskCredential['password'])"; 'User-Agent' = 'LedSlicer-release'; Accept = 'application/vnd.github+json'; 'X-GitHub-Api-Version' = '2022-11-28' }
$taskApi = 'https://api.github.com'
if ($Action -eq 'Inspect') {
    $taskUser = Invoke-RestMethod "$taskApi/user" -Headers $taskHeaders -TimeoutSec 60
    Write-Output "Authenticated: $($taskUser.login)"
    return
}
if ($Action -eq 'CreateRepository') {
    try { $taskRepo = Invoke-RestMethod "$taskApi/repos/$Repository" -Headers $taskHeaders -TimeoutSec 60 }
    catch {
        if ([int]$_.Exception.Response.StatusCode -ne 404) { throw }
        $taskBody = @{ name=$Repository.Split('/')[1]; description='LED content mapping studio: pixel-exact slicing, rotation, libmpv preview and FFmpeg export. RU/ENG.'; private=$false; has_issues=$true; has_wiki=$false; auto_init=$false; homepage='https://www.ledbell.com' } | ConvertTo-Json
        $taskRepo = Invoke-RestMethod "$taskApi/user/repos" -Headers $taskHeaders -Method Post -Body ([Text.Encoding]::UTF8.GetBytes($taskBody)) -ContentType 'application/json; charset=utf-8' -TimeoutSec 60
    }
    if ($taskRepo.private) { throw 'Refusing to change an existing private repository automatically.' }
    Write-Output $taskRepo.html_url
    return
}
if (-not $NotesFile -or $Assets.Count -eq 0) { throw 'NotesFile and release Assets are required.' }
foreach ($taskAsset in $Assets) { if (-not (Test-Path -LiteralPath $taskAsset)) { throw "Missing release asset: $taskAsset" } }
$taskBody = @{ tag_name="v$Version"; target_commitish='main'; name="Led Slicer $Version"; body=(Get-Content -LiteralPath $NotesFile -Raw); draft=$true; prerelease=$false } | ConvertTo-Json -Depth 5
Write-Output 'Creating GitHub release draft...'
$taskRelease = Invoke-RestMethod "$taskApi/repos/$Repository/releases" -Headers $taskHeaders -Method Post -Body ([Text.Encoding]::UTF8.GetBytes($taskBody)) -ContentType 'application/json; charset=utf-8' -TimeoutSec 60
foreach ($taskAsset in $Assets) {
    $taskName = [Uri]::EscapeDataString((Split-Path -Leaf $taskAsset))
    $taskUpload = "https://uploads.github.com/repos/$Repository/releases/$($taskRelease.id)/assets?name=$taskName"
    Write-Output "Uploading $(Split-Path -Leaf $taskAsset)..."
    Invoke-RestMethod $taskUpload -Headers $taskHeaders -Method Post -InFile $taskAsset -ContentType 'application/octet-stream' -TimeoutSec 1800 | Select-Object name,size
}
$taskPublished = Invoke-RestMethod "$taskApi/repos/$Repository/releases/$($taskRelease.id)" -Headers $taskHeaders -Method Patch -Body '{"draft":false}' -ContentType 'application/json; charset=utf-8' -TimeoutSec 60
Write-Output $taskPublished.html_url
