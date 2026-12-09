# The CI workflow's test jobs (ci.yml): the full matrix, and the part of it that a run started by hand may choose.
#
# A test job tests one persistence layer and transport, on one operating system, with one or two DI containers: each a
# combination of pluggable components. The full matrix is every test job CI has. A run on main runs it all, and so does a
# run started by hand with no choices. A run started by hand may choose part of it: the persistence layers, transports and
# operating systems to test, and a filter on the tests. Such a partial run never counts as a commit's
# verification (lib/CiCoverage.ps1): it tests less than the full matrix does.
#
# The full matrix is declared here, not in ci.yml, because the release gate needs it too: ci.yml's first job chooses the
# run's test jobs from it (Select-CiTestJobs.ps1), and the release gate accepts only a run that ran every one of them,
# which it tells by their names.
#
# Why the full matrix is what it is:
#   - It tests every pair of pluggable components together, on each operating system, not every combination of them:
#     each persistence layer with each DI container and transport, and each DI container with each transport.
#     AssertEveryPairIsTested checks it. The failures of July to
#     November 2026 followed the persistence layer, the transport and the operating system, never the DI container; the
#     failed matrix cases of early December fell evenly on the four containers; and the container bugs found in November
#     failed with that container whatever the persistence layer and transport. Every combination took 96 of them, 72 on
#     Linux, and each new value of a component multiplied that; every pair took 32, and a new value adds next to nothing.
#     Magnus, 2026-12-05, topic 614ccecc243d4a5083d91d27f58b3488: "Go for the quick fix right away please", meaning this
#     and the next. The measurements: dev_docs/ci-matrix-repetition. Since Compze dropped DryIoc and LightInject, the same
#     day (topic 4a831db160a2428ea3f79264dad43fb2), its Newtonsoft serializer, so that the serializer is no pluggable
#     component any more, and its HTTP transport, one combination in each job tests every pair. Since it dropped SQLite
#     too (topic 951281e7ff5a40c38209d6e6dc842746), that is 10 jobs: 6 on Linux and 4 on Windows.
#   - One job on each operating system runs every test project: on Linux the Release job, and on Windows PgSql with
#     NamedPipes. The others run only the test projects with [PCT] tests (Get-TestProjectsWithPctTests.ps1). A test outside
#     [PCT] can't reach the job's pluggable components, so it runs the same in every job, and each job ran every one of
#     them until 2026-12-05. A partial run that leaves out the job of an operating system that runs every test project has
#     the first job it chose for that operating system run them instead.
#   - Each test job tests one persistence layer and transport. Until 2026-11-14 there was a job for each combination.
#     Each of them built the solution and ran the whole suite for the few tests that depend on the combination, about 40
#     seconds of a 5-minute job, and a push waited 20 to 40 minutes for its 84 jobs. The persistence layer and the
#     transport are what a job is named after because the failures of July to November 2026 followed them.
#   - Windows runs PostgreSQL and SQL Server, as LocalDB, which GitHub's Windows image has installed, to exercise the code
#     that differs by platform and that CI otherwise never runs on Windows: the named-pipe transport (Win32 kernel pipes,
#     against the Unix-domain-socket emulation on Linux), SqlClient's networking (native code on Windows, managed code on
#     Linux) with Windows logins, and Windows paths, file locking and line endings. GitHub's service containers, in which
#     the Linux jobs run their database servers, can't run on a Windows runner. Its four combinations, two on each server,
#     test every pair of persistence layer, DI container and transport there. Until 2026-12-05 Windows ran Compze's SQLite
#     layers, which needed no server, and until 2026-12-09 PostgreSQL alone, so that Compze's own SQL Server specifications
#     ran on Windows nowhere (Magnus, 2026-12-09, topic 01ec891649c74fd494ea6e080aee1f5d).
#   - Each Windows combination's tests are split between two jobs: Compze.Tessaging.Specifications in one, the other test
#     projects in the other, so 8 Windows jobs and 14 in all. On PostgreSQL a Windows job took 7.3-8.6 minutes, about 4.5
#     of them its tests, against 4.3-5.6 for a Linux job, and was what a run waited for; the project is about a third of
#     those tests. Magnus, 2026-12-06, topic 951281e7ff5a40c38209d6e6dc842746: "Yes. Split it." The account, on GitHub Pro,
#     runs 40 jobs at once, so the more jobs don't queue a run behind another.

# A job runs every test project of the solution, or only those with [PCT] tests (see above). A job whose tests are split
# with another's runs one test project alone (-OnlyTestProject), or all of those but that one (-WithoutTestProject): its
# folder, such as test/Compze.Tessaging.Specifications.
function NewCiTestJob([string]$OperatingSystem, [string]$Persistence, [string]$Transport, [string[]]$Containers,
                      [string]$Configuration = 'Debug', [switch]$RunsEveryTestProject,
                      [string]$OnlyTestProject = '', [string]$WithoutTestProject = '') {
    [PSCustomObject]@{
        OperatingSystem      = $OperatingSystem
        Persistence          = $Persistence
        Transport            = $Transport
        Combinations         = @($Containers | ForEach-Object { NewCiCombination $Persistence $_ $Transport })
        Configuration        = $Configuration
        RunsEveryTestProject = [bool]$RunsEveryTestProject
        OnlyTestProject      = $OnlyTestProject
        WithoutTestProject   = $WithoutTestProject
        TestFilter           = ''
    }
}

function NewCiCombination([string]$Persistence, [string]$Container, [string]$Transport) {
    [PSCustomObject]@{ Persistence = $Persistence; Container = $Container; Transport = $Transport }
}

# A combination as the combinations file spells it: persistence layer, DI container and transport.
function TextOfCiCombination($Combination) {
    "$($Combination.Persistence):$($Combination.Container):$($Combination.Transport)"
}

function GetTheFullCiMatrix {
    NewCiTestJob Linux MySql Tcp Microsoft -Configuration Release -RunsEveryTestProject
    NewCiTestJob Linux MySql NamedPipes Autofac
    NewCiTestJob Linux PgSql NamedPipes Microsoft
    NewCiTestJob Linux PgSql Tcp Autofac
    NewCiTestJob Linux MsSql NamedPipes Microsoft
    NewCiTestJob Linux MsSql Tcp Autofac

    $splitOff = 'test/Compze.Tessaging.Specifications'
    NewCiTestJob Windows PgSql NamedPipes Microsoft -RunsEveryTestProject -WithoutTestProject $splitOff
    NewCiTestJob Windows PgSql NamedPipes Microsoft -OnlyTestProject $splitOff
    NewCiTestJob Windows PgSql Tcp Autofac -WithoutTestProject $splitOff
    NewCiTestJob Windows PgSql Tcp Autofac -OnlyTestProject $splitOff
    NewCiTestJob Windows MsSql NamedPipes Autofac -WithoutTestProject $splitOff
    NewCiTestJob Windows MsSql NamedPipes Autofac -OnlyTestProject $splitOff
    NewCiTestJob Windows MsSql Tcp Microsoft -WithoutTestProject $splitOff
    NewCiTestJob Windows MsSql Tcp Microsoft -OnlyTestProject $splitOff
}

# Throws, naming them, when the full matrix leaves out a pair of components on an operating system: any two of a
# persistence layer that runs on that operating system, a DI container and a transport.
function AssertEveryPairIsTested {
    $theFullMatrix = @(GetTheFullCiMatrix)
    $dimensions = 'Persistence', 'Container', 'Transport'
    $missing = foreach ($operatingSystem in @($theFullMatrix | ForEach-Object OperatingSystem | Select-Object -Unique)) {
        $jobs = @($theFullMatrix | Where-Object OperatingSystem -eq $operatingSystem)
        $combinations = @($jobs | ForEach-Object Combinations)
        $values = @{
            Persistence = @($jobs | ForEach-Object Persistence | Select-Object -Unique)
            Container   = 'Microsoft', 'Autofac'
            Transport   = 'NamedPipes', 'Tcp'
        }
        for ($first = 0; $first -lt $dimensions.Count; $first++) {
            for ($second = $first + 1; $second -lt $dimensions.Count; $second++) {
                $firstDimension, $secondDimension = $dimensions[$first], $dimensions[$second]
                foreach ($firstValue in $values[$firstDimension]) {
                    foreach ($secondValue in $values[$secondDimension]) {
                        $tested = $combinations | Where-Object { $_.$firstDimension -eq $firstValue -and $_.$secondDimension -eq $secondValue }
                        if (-not $tested) { "$operatingSystem`: $firstValue with $secondValue" }
                    }
                }
            }
        }
    }
    if ($missing) { throw "The full CI matrix leaves out pairs of components: $($missing -join '; ')." }
}

# What the job is called in the run, and so in the jobs the GitHub API lists for it: the release gate compares the names of
# a run's test jobs with those of the full matrix. A filtered job tests less than the job of the full matrix that it is
# part of, so its name says so.
function NameOfCiTestJob($Job) {
    $test = if ($Job.OperatingSystem -eq 'Windows') { 'Windows Test' } else { 'Test' }
    $name = "$test ($(@($Job.Combinations | ForEach-Object { TextOfCiCombination $_ }) -join ', '))"
    if ($Job.Configuration -eq 'Release') { $name += ', Release build' }
    if ($Job.OnlyTestProject) { $name += ", only $(Split-Path -Leaf $Job.OnlyTestProject)" }
    if ($Job.WithoutTestProject) { $name += ", without $(Split-Path -Leaf $Job.WithoutTestProject)" }
    if ($Job.TestFilter) { $name += ", only the tests $($Job.TestFilter)" }
    return $name
}

function GetTheNamesOfTheFullCiMatrix { GetTheFullCiMatrix | ForEach-Object { NameOfCiTestJob $_ } }

# The test projects the job runs, as the build-and-test action's test-projects input spells them: every, with-pct-tests,
# only:<folder>, or every-but:<folder> or with-pct-tests-but:<folder>.
function TestProjectsOfCiTestJob($Job) {
    if ($Job.OnlyTestProject) { return "only:$($Job.OnlyTestProject)" }
    $projects = if ($Job.RunsEveryTestProject) { 'every' } else { 'with-pct-tests' }
    if ($Job.WithoutTestProject) { return "$projects-but:$($Job.WithoutTestProject)" }
    return $projects
}

# What the job's dumps artifact is named after, unique in a run: its combinations, and its part of their test projects.
# Artifact names may not contain a colon.
function DumpsArtifactLabelOfCiTestJob($Job) {
    $label = @($Job.Combinations | ForEach-Object { (TextOfCiCombination $_) -replace ':', '-' }) -join '_'
    if ($Job.OnlyTestProject) { $label += "-only-$(Split-Path -Leaf $Job.OnlyTestProject)" }
    if ($Job.WithoutTestProject) { $label += "-without-$(Split-Path -Leaf $Job.WithoutTestProject)" }
    return $label
}

# The values a choice is made from, such as each persistence layer, as the full matrix spells them, from a list separated
# by commas or spaces, spelled in any case. An empty list chooses every value. Throws on a value the full matrix doesn't
# have, so that a misspelled choice fails the run rather than choosing nothing.
function ParseCiChoice([string]$Choice, [string]$WhatIsChosen, [string[]]$TheFullMatrixValues) {
    $chosen = @($Choice -split '[,\s]+' | Where-Object { $_ })
    if ($chosen.Count -eq 0) { return $TheFullMatrixValues }
    foreach ($value in $chosen) {
        if ($value -notin $TheFullMatrixValues) {
            throw "CI has no $WhatIsChosen '$value'. Those it has: $($TheFullMatrixValues -join ', ')."
        }
    }
    return @($TheFullMatrixValues | Where-Object { $_ -in $chosen })
}

# The test jobs of the full matrix whose persistence layer, transport and operating system are each among those chosen,
# with the test filter. An empty choice chooses every value, so with no choices at all this is the full matrix. One job of each operating system chosen runs every test project: the full matrix's own, or, when the choices
# leave that out, the first job chosen for that operating system.
function SelectCiTestJobs([string]$PersistenceLayers, [string]$Transports, [string]$OperatingSystems, [string]$TestFilter) {
    $theFullMatrix = @(GetTheFullCiMatrix)
    function ValuesOf([string]$Property) { @($theFullMatrix | ForEach-Object $Property | Select-Object -Unique) }

    $persistenceLayersChosen = ParseCiChoice $PersistenceLayers 'persistence layer' (ValuesOf Persistence)
    $transportsChosen = ParseCiChoice $Transports 'transport' (ValuesOf Transport)
    $operatingSystemsChosen = ParseCiChoice $OperatingSystems 'operating system' (ValuesOf OperatingSystem)

    function IsChosen($Job) {
        $Job.Persistence -in $persistenceLayersChosen -and $Job.Transport -in $transportsChosen -and
        $Job.OperatingSystem -in $operatingSystemsChosen
    }

    foreach ($job in $theFullMatrix) { $job.TestFilter = $TestFilter.Trim() }
    $chosenJobs = @($theFullMatrix | Where-Object { IsChosen $_ })
    foreach ($operatingSystem in @($chosenJobs | ForEach-Object OperatingSystem | Select-Object -Unique)) {
        $jobsOfTheOperatingSystem = @($chosenJobs | Where-Object OperatingSystem -eq $operatingSystem)
        if (-not ($jobsOfTheOperatingSystem | Where-Object RunsEveryTestProject)) {
            @($jobsOfTheOperatingSystem | Where-Object { -not $_.OnlyTestProject })[0].RunsEveryTestProject = $true
        }
    }
    $chosenJobs
}
