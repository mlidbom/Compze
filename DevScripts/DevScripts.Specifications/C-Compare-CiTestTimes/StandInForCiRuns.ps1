# Four CI runs, each with one test job. Run 4 is the one to compare with the three before it. Each job's log has the steps of the
# repository's own .github/actions/build-and-test, so that a changed step that C-Compare-CiTestTimes no longer finds fails its
# specification.
# The scenario can leave a step out of a run's log, and give run 4's job another conclusion than success.
$script:secondsOfRuns = @{
    1 = @{ Build = 40; Test = 50 }
    2 = @{ Build = 50; Test = 70 }
    3 = @{ Build = 60; Test = 60 }
    4 = @{ Build = 50; Test = 90 }
}

# Each step of the action: its name, the line that GitHub starts it with in the log, and the headings that its script prints.
function script:Get-StepsOfBuildAndTest {
    $step = $null
    $scriptStarts = $false
    foreach ($line in Get-Content -LiteralPath "$script:CompzeRoot/.github/actions/build-and-test/action.yml") {
        if ($scriptStarts) {
            $step.FirstLine = $line.Trim()
            $scriptStarts = $false
        }
        switch -Regex ($line) {
            '^    - name: (.+)$' {
                if ($step) { $step }
                $step = [pscustomobject]@{ Name = $Matches[1]; FirstLine = ''; Headings = @() }
            }
            '^      run: \|$' { $scriptStarts = $true }
            '^      (?:run|uses): ([^|].*)$' { $step.FirstLine = $Matches[1] }
            '^\s+echo "(===== .+ =====)"$' { $step.Headings += $Matches[1] }
        }
    }
    $step
}

# The log of the run's job, each line with the time GitHub wrote it. Only the build and the tests take any time.
function script:Get-LogOfRun([int]$Run) {
    $time = [datetimeoffset]'2027-01-01T03:00:00Z'
    foreach ($step in Get-StepsOfBuildAndTest) {
        if ($env:STEP_MISSING_FROM_A_LOG -eq "$($step.Name) of run $Run") { continue }
        "$($time.ToString('o')) ##[group]Run $($step.FirstLine)"
        $seconds = $script:secondsOfRuns[$Run][$step.Name]
        if ($seconds) { $time = $time.AddSeconds($seconds) }
        foreach ($heading in $step.Headings) { "$($time.ToString('o')) $heading" }
    }
}

# Responses as gh prints them after applying --jq.
function script:gh {
    $global:LASTEXITCODE = 0
    $request = "$args"
    switch -Regex ($request) {
        '^run list .* --status success ' { return 4..1 | ForEach-Object { "$_`t2027-01-01T0$($_):00:00Z" } }
        '/actions/runs/(\d) --jq \.created_at$' { return "2027-01-01T0$($Matches[1]):00:00Z" }
        '/actions/runs/(\d)/jobs ' {
            $run = $Matches[1]
            $conclusion = if ($run -eq '4') { $env:CONCLUSION_OF_RUN_4 } else { 'success' }
            return "$($run)00`t$conclusion`tTest (PgSql:Microsoft:Tcp)"
        }
        '/actions/jobs/(\d)00/logs$' { return Get-LogOfRun $Matches[1] }
        default { throw "Unexpected gh request: $request" }
    }
}
