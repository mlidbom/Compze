# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Compare-CiTestTimes {
    <#
    .SYNOPSIS
    Compares how long each test job of a CI run took to build and to run its tests with the jobs of the same names in earlier runs

    .DESCRIPTION
    For a change that may make the tests faster or slower, such as one to the test harness or to how the test processes
    run: CI is Compze's real gate, and its runners' speed varies from run to run, so one run is compared with several
    earlier ones.

    It reads each job's log, whose every line carries the time GitHub wrote it, and times two parts of the build-and-test
    action (.github/actions/build-and-test):
    - the build: from the start of its Build step to the start of the step after it;
    - the tests: from the start of its Test step to the list of the run's slowest tests, which the step prints after its
      last dotnet test.
    A change to the tests changes the build little, so the build times show how fast each run's runners were.

    It throws when the log of a job that succeeded lacks either part: the action's steps have then changed, and this command
    must follow.

    A job's log is cached under $env:TEMP once read, since the log of a job that has completed never changes.

    .PARAMETER RunId
    The CI run to compare with the others: its job of each name is compared with the jobs of that name in the others

    .PARAMETER BaselineRunIds
    The runs to compare it with. Without it, the latest BaselineRunCount successful CI runs, on any branch, started before
    it, that ran test jobs of the same names as it, which it lists: main's runs alone aren't enough, since most of them run
    no tests, the run of the branch merged having covered their commit. A branch's run may hold changes of its own that
    make its tests faster or slower: name the runs to compare with to leave such a run out.

    .PARAMETER BaselineRunCount
    How many runs to compare it with, when BaselineRunIds is left out

    .OUTPUTS
    PSCustomObject for each test job of the run, with properties:
    - Job: its name
    - TestSeconds, BuildSeconds: how long its tests and its build took; empty when the job failed before the end of that part
    - BaselineTestMedianSeconds, BaselineTestMinimumSeconds, BaselineTestMaximumSeconds: the tests of the jobs of that name in
      the other runs
    - TestChangePercent: TestSeconds against BaselineTestMedianSeconds; negative when the run's tests were faster
    - BaselineBuildMedianSeconds: the builds of the jobs of that name in the other runs
    - BaselineJobs: how many of the other runs had a job of that name with both parts in its log

    .EXAMPLE
    C-Compare-CiTestTimes -RunId 48234352834 | Format-Table
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory)]
        [long]$RunId,

        [long[]]$BaselineRunIds,

        [int]$BaselineRunCount = 5
    )

    $ErrorActionPreference = 'Stop'
    . "$script:CompzeRoot/.github/scripts/lib/GitHubReads.ps1"
    $repository = 'mlidbom/Compze'

    $testJobsOfTheRun = @(Get-CiTestJobs -Repository $repository -RunId $RunId)
    if (-not $BaselineRunIds) {
        $BaselineRunIds = @(Get-EarlierRunsWithTheSameTestJobs -Repository $repository -RunId $RunId -TestJobs $testJobsOfTheRun -Count $BaselineRunCount)
        Write-Host "Compared with the CI runs $($BaselineRunIds -join ', ')"
    }

    $jobsOfTheRun = Get-CiTestJobTimes -Repository $repository -TestJobs $testJobsOfTheRun
    $jobsOfTheBaseline = @($BaselineRunIds | ForEach-Object { Get-CiTestJobTimes -Repository $repository -TestJobs (Get-CiTestJobs -Repository $repository -RunId $_) })

    foreach ($job in $jobsOfTheRun) {
        $baseline = @($jobsOfTheBaseline | Where-Object { $_.Job -eq $job.Job -and $null -ne $_.TestSeconds -and $null -ne $_.BuildSeconds })
        $baselineTests = @($baseline.TestSeconds | Sort-Object)
        $baselineTestMedian = Get-MedianOf $baselineTests
        [pscustomobject]@{
            Job                        = $job.Job
            TestSeconds                = $job.TestSeconds
            BaselineTestMedianSeconds  = $baselineTestMedian
            BaselineTestMinimumSeconds = if ($baselineTests) { $baselineTests[0] } else { $null }
            BaselineTestMaximumSeconds = if ($baselineTests) { $baselineTests[-1] } else { $null }
            TestChangePercent          = if ($null -ne $job.TestSeconds -and $baselineTestMedian) { [math]::Round(100 * ($job.TestSeconds - $baselineTestMedian) / $baselineTestMedian, 1) } else { $null }
            BuildSeconds               = $job.BuildSeconds
            BaselineBuildMedianSeconds = Get-MedianOf @($baseline.BuildSeconds | Sort-Object)
            BaselineJobs               = $baseline.Count
        }
    }
}

function Get-CiTestJobs([string]$Repository, [long]$RunId) {
    # The test jobs that ran in the run, each with its RunId, Id, Conclusion and Name. A run whose tests a run before it
    # covered, as many of main's do, has none.
    InvokeGitHubRead 'api', '--paginate', "repos/$Repository/actions/runs/$RunId/jobs", '--jq', '.jobs[] | select(.conclusion != "skipped" and (.name | test("^(Windows )?Test "))) | "\(.id)\t\(.conclusion)\t\(.name)"' |
        ForEach-Object {
            $id, $conclusion, $name = $_ -split "`t", 3
            [pscustomobject]@{ RunId = $RunId; Id = $id; Conclusion = $conclusion; Name = $name }
        }
}

function Get-EarlierRunsWithTheSameTestJobs([string]$Repository, [long]$RunId, [object[]]$TestJobs, [int]$Count) {
    # The latest successful CI runs, on any branch, started before the run, that ran test jobs of the same names as it: of
    # the same matrix. Main's runs alone aren't enough, since most of them run no tests: the run of the branch merged
    # covered its commit.
    $startOfTheRun = [datetimeoffset]::Parse((InvokeGitHubRead 'api', "repos/$Repository/actions/runs/$RunId", '--jq', '.created_at'))
    $candidates = InvokeGitHubRead 'run', 'list', '--repo', $Repository, '--workflow', 'ci.yml', '--status', 'success', '--limit', '100', '--json', 'databaseId,createdAt', '--jq', '.[] | "\(.databaseId)\t\(.createdAt)"'
    $found = 0
    foreach ($candidate in $candidates) {
        if ($found -ge $Count) { break }
        $id, $created = $candidate -split "`t", 2
        if ([long]$id -eq $RunId -or [datetimeoffset]::Parse($created) -ge $startOfTheRun) { continue }
        $names = @(Get-CiTestJobs -Repository $Repository -RunId $id).Name
        if ($names -and -not (Compare-Object $names @($TestJobs.Name))) {
            [long]$id
            $found++
        }
    }
}

function Get-CiTestJobTimes([string]$Repository, [object[]]$TestJobs) {
    # Each test job with how long its build and its tests took, as C-Compare-CiTestTimes describes. GitHub starts each step in
    # a job's log with the first line of the step's script.
    foreach ($job in $TestJobs) {
        $log = Get-CiJobLog -Repository $Repository -JobId $job.Id
        $buildSeconds = Get-SecondsBetween $log '^##\[group\]Run case "\$BUILD" in$' '^##\[group\]Run '
        $testSeconds = Get-SecondsBetween $log "^##\[group\]Run # What this job's dotnet test runs" '^===== The slowest tests of the run =====$'
        if ($job.Conclusion -eq 'success') { Assert-BuildAndTestsFoundInLog $job $buildSeconds $testSeconds }
        [pscustomobject]@{ Job = $job.Name; BuildSeconds = $buildSeconds; TestSeconds = $testSeconds }
    }
}

function Assert-BuildAndTestsFoundInLog([object]$Job, [object]$BuildSeconds, [object]$TestSeconds) {
    # A job that succeeded built and ran its tests. When its log seems to lack either, Get-CiTestJobTimes looks for lines that
    # the job's steps don't print. From 2026-12-11 to 2027-01-01 it didn't find the build, and every comparison was empty.
    $missing = @(if ($null -eq $BuildSeconds) { 'build' }; if ($null -eq $TestSeconds) { 'tests' }) -join ' and '
    if ($missing) {
        throw "The job '$($Job.Name)' of CI run $($Job.RunId) succeeded, but C-Compare-CiTestTimes doesn't find its $missing in its log. " +
              "If the steps of .github/actions/build-and-test have changed, change the patterns in Get-CiTestJobTimes. " +
              "If the run is older than such a change, name runs with today's steps in -BaselineRunIds."
    }
}

function Get-CiJobLog([string]$Repository, [string]$JobId) {
    # The lines of a completed job's log, read from GitHub the first time and from the copy cached under $env:TEMP after.
    $folder = Join-Path $env:TEMP 'compze-ci-job-logs'
    $path = Join-Path $folder "$JobId.log"
    if (-not (Test-Path -LiteralPath $path)) {
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $lines = InvokeGitHubRead 'api', '--allow-escape-sequences', "repos/$Repository/actions/jobs/$JobId/logs"
        [IO.File]::WriteAllLines("$path.partial", [string[]]$lines)
        Move-Item -LiteralPath "$path.partial" -Destination $path -Force
    }
    [IO.File]::ReadAllLines($path)
}

function Get-SecondsBetween([string[]]$Log, [string]$StartPattern, [string]$EndPattern) {
    # The seconds from the first line whose text, after GitHub's time, matches StartPattern to the first line after it that
    # matches EndPattern: empty when either is missing.
    $start = $null
    foreach ($line in $Log) {
        $time, $text = $line.TrimStart([char]0xFEFF) -split ' ', 2
        if ($null -eq $start) {
            if ($text -match $StartPattern) { $start = [datetimeoffset]::Parse($time) }
        } elseif ($text -match $EndPattern) {
            return [math]::Round(([datetimeoffset]::Parse($time) - $start).TotalSeconds, 1)
        }
    }
    $null
}

function Get-MedianOf([double[]]$SortedValues) {
    if (-not $SortedValues) { return $null }
    $middle = [math]::Floor($SortedValues.Count / 2)
    if ($SortedValues.Count % 2) { $SortedValues[$middle] } else { [math]::Round(($SortedValues[$middle - 1] + $SortedValues[$middle]) / 2, 1) }
}
