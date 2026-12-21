# A Create Releases run (publish-nuget.yml) and its jobs, as C-Wait-ForReleaseToFinishPublishing follows them. DevScripts
# dot-sources this file into an interactive PowerShell session, so nothing in it may call exit. Needs gh, with read access
# to the repository's Actions.

. "$PSScriptRoot/GitHubReads.ps1"

function GetCreateReleasesRun([string]$Repository, [long]$RunId) {
    $run = InvokeGitHubRead 'run', 'view', $RunId, '--repo', $Repository, '--json', 'workflowName,url,status,jobs,number,headSha,createdAt,startedAt' | ConvertFrom-Json
    if ($run.workflowName -cne 'Create Releases') { throw "$($run.url) is a '$($run.workflowName)' run. Expected Create Releases." }
    return $run
}

function IsGitHubLateToStart($Run) {
    # By GitHub's documentation, a run that waits for another in its concurrency group is 'pending', not 'queued': it isn't late.
    return $Run.status -eq 'queued' -and !$Run.jobs -and ([DateTimeOffset]::UtcNow - [DateTimeOffset]$Run.startedAt).TotalMinutes -ge 3
}

function GetReleaseJob($Run, [string]$JobName) {
    # GitHub lists the reusable workflow's job as "shared-feed / publish", or just "shared-feed" when skipped.
    $Run.jobs | Where-Object { $_.name -ceq $JobName -or ($JobName -ceq 'shared-feed' -and $_.name -ceq 'shared-feed / publish') }
}
