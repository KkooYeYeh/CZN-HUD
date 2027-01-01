#requires -Version 7.2
param([Parameter(Mandatory)][string]$Tag, [string]$ReplaceId)
$ErrorActionPreference = 'Stop'
$repo = $env:GITHUB_REPOSITORY
$api = "https://api.github.com/repos/$repo"
$auth = @{Authorization="Bearer $env:GH_TOKEN"; Accept='application/vnd.github+json'}
function Request($method, $path, $data = $null) {
    $argsForApi = @{Method=$method; Uri="$api/$path"; Headers=$auth}
    if ($null -ne $data) {
        $argsForApi.Body = [Text.Encoding]::UTF8.GetBytes(($data | ConvertTo-Json -Compress))
        $argsForApi.ContentType = 'application/json'
    }
    Invoke-RestMethod @argsForApi
}
if ($Tag -cnotmatch '^v[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Invalid tag' }
$commit = (Request GET "commits/refs/tags/$Tag").sha
$manualMain = $env:GITHUB_EVENT_NAME -eq 'workflow_dispatch' -and $env:GITHUB_REF -eq 'refs/heads/main'
if ($commit -ne $env:GITHUB_SHA) {
    # Repackage the tagged build using the workflow and artwork from main.
    if (!$manualMain -or (Request GET 'commits/main').sha -ne $env:GITHUB_SHA) { throw 'Use the release tag or manually run from current main' }
    $tagBuild = Request GET "contents/src/BuildInfo.json?ref=$commit"
    $localBuild = git hash-object --no-filters src/BuildInfo.json
    if ($LASTEXITCODE -or !$tagBuild.sha -or $tagBuild.sha -ne $localBuild) { throw 'Build does not match the release tag' }
}
$title = "CZN HUD $Tag"
$notes = ".github/releases/$Tag.md"
$body = if (Test-Path -LiteralPath $notes) { Get-Content -LiteralPath $notes -Raw } else { '' }
$draftTag = $Tag
if ($ReplaceId) {
    if ($ReplaceId -notmatch '^[0-9]+$' -or !$manualMain) { throw 'Replacement requires a release ID and a manual run from main' }
    $old = Request GET 'releases/latest'
    if ("$($old.id)" -cne $ReplaceId -or $old.tag_name -cne $Tag -or $old.name -cne $title -or $old.immutable -or
        $old.assets.Count -ne 2 -or $old.assets.name -cnotcontains 'CZN-HUD.zip' -or $old.assets.name -cnotcontains 'CZN-HUD-Update.zip') {
        throw 'Latest release does not match the requested replacement'
    }
    $body = $old.body
    # A temporary draft name avoids a duplicate live tag. Never publish that name.
    $draftTag = "pending-$Tag-$env:GITHUB_RUN_ID-$env:GITHUB_RUN_ATTEMPT"
} elseif ($manualMain) {
    try {
        $null = Request GET "releases/tags/$Tag"
        throw "A release already exists for $Tag"
    } catch [Microsoft.PowerShell.Commands.HttpResponseException] {
        if ($_.Exception.Response.StatusCode -ne 404) { throw }
    }
}
$draft = Request POST releases @{tag_name=$draftTag; target_commitish=$commit; name=$title; body=$body; draft=$true}
if (!$draft.draft -or !$draft.id) { throw 'Draft creation failed' }
$id = $draft.id
Write-Host "Prepared draft $id"
foreach ($name in 'CZN-HUD.zip','CZN-HUD-Update.zip') {
    $file = Join-Path $env:RUNNER_TEMP "packages/$name"
    $url = "https://uploads.github.com/repos/$repo/releases/$id/assets?name=$name"
    $asset = Invoke-RestMethod -Method Post -Uri $url -Headers $auth -InFile $file -ContentType 'application/zip'
    if ($asset.state -ne 'uploaded' -or $asset.name -cne $name -or $asset.digest -ne "sha256:$((Get-FileHash $file).Hash)") {
        throw "Upload verification failed: $name"
    }
}
$ready = Request GET "releases/$id"
if (!$ready.draft -or $ready.assets.Count -ne 2 -or $ready.tag_name -cne $draftTag) { throw 'Draft changed' }
if (!$ReplaceId) { Write-Host 'Ready for review'; return }

# Keep the public release online until both replacement uploads have succeeded.
$latest = Request GET 'releases/latest'
if ($latest.id -ne $old.id -or $latest.updated_at -ne $old.updated_at -or $latest.body -cne $old.body -or
    (Request GET "commits/refs/tags/$Tag").sha -ne $commit -or (Request GET 'commits/main').sha -ne $env:GITHUB_SHA) {
    throw 'Release or branch changed during preparation'
}
$null = Request DELETE "releases/$ReplaceId"
for ($attempt=1; $attempt -le 3; $attempt++) {
    try {
        $published = Request PATCH "releases/$id" @{tag_name=$Tag; draft=$false; make_latest='true'}
        if ($published.tag_name -cne $Tag -or $published.draft) { throw "Review draft $id" }
        Write-Host $published.html_url
        return
    } catch {
        if ($attempt -eq 3) { throw }
        Start-Sleep -Seconds 2
    }
}
