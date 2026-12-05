# The CI workflow's test jobs (ci.yml): the full matrix, and the part of it that a run started by hand may choose.
#
# A test job tests one persistence layer and transport, on one operating system, with one or two combinations of a DI
# container and a serializer. The full matrix is every test job CI has. A run on main runs it all, and so does a run
# started by hand with no choices. A run started by hand may choose part of it: the persistence layers, serializers,
# transports and operating systems to test, and a filter on the tests. Such a partial run never counts as a commit's
# verification (lib/CiCoverage.ps1): it tests less than the full matrix does.
#
# The full matrix is declared here, not in ci.yml, because the release gate needs it too: ci.yml's first job chooses the
# run's test jobs from it (Select-CiTestJobs.ps1), and the release gate accepts only a run that ran every one of them,
# which it tells by their names.
#
# Why the full matrix is what it is:
#   - It tests every pair of pluggable components together, on each operating system, not every combination of them:
#     each persistence layer with each DI container, serializer and transport, each DI container with each serializer and
#     transport, and each serializer with each transport. AssertEveryPairIsTested checks it. The failures of July to
#     November 2026 followed the persistence layer, the transport and the operating system, never the DI container; the
#     failed matrix cases of early December fell evenly on the four containers; and the container bugs found in November
#     failed with that container whatever the persistence layer and transport. Every combination took 96 of them, 72 on
#     Linux, and each new value of a component multiplied that; every pair takes 32, and a new value adds next to nothing.
#     Magnus, 2026-12-05, topic 614ccecc243d4a5083d91d27f58b3488: "Go for the quick fix right away please", meaning this
#     and the next. The measurements: dev_docs/ci-matrix-repetition.
#   - One job on each operating system runs every test project: on Linux the Release job, and on Windows SqliteMemory with
#     AspNetCore. The others run only the test projects with [PCT] tests (Get-TestProjectsWithPctTests.ps1). A test outside
#     [PCT] can't reach the job's pluggable components, so it runs the same in every job, and each job ran every one of
#     them until 2026-12-05. A partial run that leaves out the job of an operating system that runs every test project has
#     the first job it chose for that operating system run them instead.
#   - Each test job tests one persistence layer and transport. Until 2026-11-14 there was a job for each combination.
#     Each of them built the solution and ran the whole suite for the few tests that depend on the combination, about 40
#     seconds of a 5-minute job, and a push waited 20 to 40 minutes for its 84 jobs. The persistence layer and the
#     transport are what a job is named after because the failures of July to November 2026 followed them.
#   - Windows runs the container-free persistence layers, SqliteMemory and Sqlite, to exercise the code that differs by
#     platform and that CI otherwise never runs on Windows: the named-pipe transport (Win32 kernel pipes, against the
#     Unix-domain-socket emulation on Linux), the Sqlite process lock's OS mutex, and Windows paths, file locking and line
#     endings. The database servers run only on Linux, because GitHub's service containers can't run on a Windows runner.

function NewCiTestJob([string]$OperatingSystem, [string]$Persistence, [string]$Transport, [string[]]$ContainersAndSerializers,
                      [string]$Configuration = 'Debug', [switch]$RunsEveryTestProject) {
    [PSCustomObject]@{
        OperatingSystem      = $OperatingSystem
        Persistence          = $Persistence
        Transport            = $Transport
        Combinations         = @($ContainersAndSerializers | ForEach-Object {
            $containerAndSerializer = $_ -split ':'
            NewCiCombination $Persistence $containerAndSerializer[0] $containerAndSerializer[1] $Transport
        })
        Configuration        = $Configuration
        RunsEveryTestProject = [bool]$RunsEveryTestProject
        TestFilter           = ''
    }
}

function NewCiCombination([string]$Persistence, [string]$Container, [string]$Serializer, [string]$Transport) {
    [PSCustomObject]@{ Persistence = $Persistence; Container = $Container; Serializer = $Serializer; Transport = $Transport }
}

# A combination as the combinations file spells it: persistence layer, DI container, serializer and transport.
function TextOfCiCombination($Combination) {
    "$($Combination.Persistence):$($Combination.Container):$($Combination.Serializer):$($Combination.Transport)"
}

function GetTheFullCiMatrix {
    NewCiTestJob Linux SqliteMemory AspNetCore 'Microsoft:SystemTextJson', 'LightInject:SystemTextJson' -Configuration Release -RunsEveryTestProject
    NewCiTestJob Linux SqliteMemory NamedPipes 'Autofac:Newtonsoft'
    NewCiTestJob Linux SqliteMemory Tcp 'DryIoc:SystemTextJson'
    NewCiTestJob Linux Sqlite AspNetCore 'Autofac:SystemTextJson'
    NewCiTestJob Linux Sqlite NamedPipes 'DryIoc:SystemTextJson', 'Microsoft:SystemTextJson'
    NewCiTestJob Linux Sqlite Tcp 'LightInject:Newtonsoft'
    NewCiTestJob Linux PgSql AspNetCore 'DryIoc:Newtonsoft'
    NewCiTestJob Linux PgSql NamedPipes 'LightInject:SystemTextJson'
    NewCiTestJob Linux PgSql Tcp 'Microsoft:SystemTextJson', 'Autofac:SystemTextJson'
    NewCiTestJob Linux MySql AspNetCore 'LightInject:Newtonsoft', 'DryIoc:SystemTextJson'
    NewCiTestJob Linux MySql NamedPipes 'Microsoft:SystemTextJson'
    NewCiTestJob Linux MySql Tcp 'Autofac:SystemTextJson'
    NewCiTestJob Linux MsSql AspNetCore 'Microsoft:Newtonsoft'
    NewCiTestJob Linux MsSql NamedPipes 'Autofac:SystemTextJson', 'LightInject:SystemTextJson'
    NewCiTestJob Linux MsSql Tcp 'DryIoc:SystemTextJson'

    NewCiTestJob Windows SqliteMemory AspNetCore 'Microsoft:SystemTextJson', 'Autofac:Newtonsoft' -RunsEveryTestProject
    NewCiTestJob Windows SqliteMemory NamedPipes 'DryIoc:SystemTextJson', 'LightInject:Newtonsoft'
    NewCiTestJob Windows SqliteMemory Tcp 'Microsoft:Newtonsoft', 'Autofac:SystemTextJson'
    NewCiTestJob Windows Sqlite AspNetCore 'DryIoc:Newtonsoft', 'LightInject:SystemTextJson'
    NewCiTestJob Windows Sqlite NamedPipes 'Microsoft:SystemTextJson', 'Autofac:SystemTextJson'
    NewCiTestJob Windows Sqlite Tcp 'DryIoc:SystemTextJson', 'LightInject:SystemTextJson'
}

# Throws, naming them, when the full matrix leaves out a pair of components on an operating system: any two of a
# persistence layer that runs on that operating system, a DI container, a serializer and a transport.
function AssertEveryPairIsTested {
    $theFullMatrix = @(GetTheFullCiMatrix)
    $dimensions = 'Persistence', 'Container', 'Serializer', 'Transport'
    $missing = foreach ($operatingSystem in @($theFullMatrix | ForEach-Object OperatingSystem | Select-Object -Unique)) {
        $jobs = @($theFullMatrix | Where-Object OperatingSystem -eq $operatingSystem)
        $combinations = @($jobs | ForEach-Object Combinations)
        $values = @{
            Persistence = @($jobs | ForEach-Object Persistence | Select-Object -Unique)
            Container   = 'Microsoft', 'Autofac', 'DryIoc', 'LightInject'
            Serializer  = 'SystemTextJson', 'Newtonsoft'
            Transport   = 'AspNetCore', 'NamedPipes', 'Tcp'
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
    if ($Job.TestFilter) { $name += ", only the tests $($Job.TestFilter)" }
    return $name
}

function GetTheNamesOfTheFullCiMatrix { GetTheFullCiMatrix | ForEach-Object { NameOfCiTestJob $_ } }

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
# with only the combinations of the serializers chosen, and the test filter. A job left with no combination isn't chosen.
# An empty choice chooses every value, so with no choices at all this is the full matrix. One job of each operating system chosen runs every test project: the full matrix's own, or, when the choices
# leave that out, the first job chosen for that operating system.
function SelectCiTestJobs([string]$PersistenceLayers, [string]$Serializers, [string]$Transports, [string]$OperatingSystems, [string]$TestFilter) {
    $theFullMatrix = @(GetTheFullCiMatrix)
    function ValuesOf([string]$Property) { @($theFullMatrix | ForEach-Object $Property | Select-Object -Unique) }

    $persistenceLayersChosen = ParseCiChoice $PersistenceLayers 'persistence layer' (ValuesOf Persistence)
    $serializersChosen = ParseCiChoice $Serializers 'serializer' @($theFullMatrix | ForEach-Object Combinations | ForEach-Object Serializer | Select-Object -Unique)
    $transportsChosen = ParseCiChoice $Transports 'transport' (ValuesOf Transport)
    $operatingSystemsChosen = ParseCiChoice $OperatingSystems 'operating system' (ValuesOf OperatingSystem)

    function IsChosen($Job) {
        $Job.Persistence -in $persistenceLayersChosen -and $Job.Transport -in $transportsChosen -and
        $Job.OperatingSystem -in $operatingSystemsChosen -and $Job.Combinations.Count -gt 0
    }

    foreach ($job in $theFullMatrix) {
        $job.Combinations = @($job.Combinations | Where-Object Serializer -in $serializersChosen)
        $job.TestFilter = $TestFilter.Trim()
    }
    $chosenJobs = @($theFullMatrix | Where-Object { IsChosen $_ })
    foreach ($operatingSystem in @($chosenJobs | ForEach-Object OperatingSystem | Select-Object -Unique)) {
        $jobsOfTheOperatingSystem = @($chosenJobs | Where-Object OperatingSystem -eq $operatingSystem)
        if (-not ($jobsOfTheOperatingSystem | Where-Object RunsEveryTestProject)) { $jobsOfTheOperatingSystem[0].RunsEveryTestProject = $true }
    }
    $chosenJobs
}
