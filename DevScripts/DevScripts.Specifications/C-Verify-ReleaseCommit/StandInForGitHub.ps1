# Git reads the scenario repository as the pushed branch. Its first commit has a CI run.
# The scenario adds a commit, and can leave the earlier run in progress, partial or with warnings.
$env:GIT_CONFIG_COUNT = '1'
$env:GIT_CONFIG_KEY_0 = "url.$($script:CompzeRoot.Replace('\', '/')).insteadOf"
$env:GIT_CONFIG_VALUE_0 = 'https://github.com/mlidbom/Compze.git'
$script:pushed = git rev-parse HEAD
$script:previous = git rev-parse HEAD~1
$script:dispatched = $false
$script:waited = $false

# Responses as gh prints them after applying --jq, using the real matrix of CiTestJobs.ps1.
function script:gh {
    $global:LASTEXITCODE = 0
    $request = "$args"
    $runs = 'https://github.com/mlidbom/Compze/actions/runs'
    switch -Regex ($request) {
        '^workflow run ci.yml --repo mlidbom/Compze --ref main$' {
            if ($script:dispatched) { throw 'CI started twice' }
            $script:dispatched = $true
            return "$runs/3"
        }
        '^run watch (\d+) ' {
            $script:waited = $true
            return
        }
        '^run view \d+ .* --json status ' { return 'completed' }
        '/actions/runs/[23] --jq .head_sha$' { return $script:pushed }
        '/actions/workflows/ci.yml/runs\?head_sha=([a-f0-9]+)&' {
            if ($Matches[1] -eq $script:pushed) {
                if ($script:dispatched) { "3`t$script:pushed`tcompleted`tsuccess`tmain`t$runs/3`tworkflow_dispatch`tCI" }
                "2`t$script:pushed`tcompleted`tsuccess`tmain`t$runs/2`tpush`tSkipped its tests"
            } elseif ($Matches[1] -eq $script:previous) {
                $status = if ($env:EARLIER_RUN -eq 'running' -and !$script:waited) { "in_progress`t" } else { "completed`tsuccess" }
                "1`t$script:previous`t$status`tmain`t$runs/1`tworkflow_dispatch`tCI"
            }
            return
        }
        '/actions/runs/(\d+)/jobs\?' {
            $run = $Matches[1]
            if ($run -eq '2') { return "Choose the test jobs`tsuccess`t200" }
            $jobs = @(GetTheNamesOfTheFullCiMatrix)
            if ($run -eq '1' -and $env:EARLIER_RUN -eq 'partial') { $jobs = @($jobs[0]) }
            $id = 100 * [int]$run
            foreach ($job in $jobs) { $id++; "$job`tsuccess`t$id" }
            "Wait`tskipped`t999"
            return
        }
        '/actions/jobs/([13]\d\d)/logs$' {
            if ($Matches[1] -eq '101' -and $env:EARLIER_RUN -eq 'warning') { return '    1 Warning(s)' }
            return '    0 Warning(s)'
        }
        default { throw "Unexpected gh request: $request" }
    }
}
