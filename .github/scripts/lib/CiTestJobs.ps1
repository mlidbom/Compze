# The CI workflow's test jobs (ci.yml): the full matrix, and the part of it that a run started by hand may choose.
#
# A test job tests one persistence layer, serializer and transport, with every DI container, on one operating system. The
# full matrix is every test job CI has. A run on main runs it all, and so does a run started by hand with no choices. A run
# started by hand may choose part of it: the persistence layers, serializers, transports and operating systems to test,
# and a filter on the tests. Such a partial run never counts as a commit's verification (lib/CiCoverage.ps1): it tests
# less than the full matrix does.
#
# The full matrix is declared here, not in ci.yml, because the release gate needs it too: ci.yml's first job chooses the
# run's test jobs from it (Select-CiTestJobs.ps1), and the release gate accepts only a run that ran every one of them,
# which it tells by their names.
#
# Why the full matrix is what it is:
#   - Each test job tests one persistence layer and transport with every DI container: four combinations in its
#     combinations file, and every test that uses pluggable components runs once for each. Until 2026-11-14 there was a
#     job for each combination. Each of them built the solution and ran the whole suite for the few tests that depend on
#     the combination, about 40 seconds of a 5-minute job, and a push waited 20 to 40 minutes for its 84 jobs. The
#     persistence layer and the transport are what a job is named after because the failures of July to November 2026
#     followed them, and the operating system, but not the DI container.
#   - System.Text.Json, the default serializer, runs with every combination. Newtonsoft runs with SqliteMemory alone: the
#     specifications of the serializers themselves, [PCTSerializer], run on both serializers in every job anyway. One of
#     the Newtonsoft jobs builds and tests the Release configuration.
#   - Windows runs the container-free persistence layers, SqliteMemory and Sqlite, to exercise the code that differs by
#     platform and that CI otherwise never runs on Windows: the named-pipe transport (Win32 kernel pipes, against the
#     Unix-domain-socket emulation on Linux), the Sqlite process lock's OS mutex, and Windows paths, file locking and line
#     endings. The database servers run only on Linux, because GitHub's service containers can't run on a Windows runner.
#
# todo: Consider which combinations CI has to run for us to feel safe (Magnus, 2026-11-14). It runs every one: each
#   persistence layer with each DI container and each transport on Linux, and the Sqlite ones again on Windows. Four to a
#   job made the wait bearable, so this is no longer urgent, but each pluggable component added still multiplies the work.
#   A place to start (Claude's suggestion, not decided): every pair of components together at least once, and the full
#   matrix only before a release. That is 26 combinations where three transports make 84.

function NewCiTestJob([string]$OperatingSystem, [string]$Persistence, [string]$Serializer, [string]$Transport, [string]$Configuration) {
    [PSCustomObject]@{
        OperatingSystem = $OperatingSystem
        Persistence     = $Persistence
        Serializer      = $Serializer
        Transport       = $Transport
        Configuration   = $Configuration
        TestFilter      = ''
    }
}

function GetTheFullCiMatrix {
    $transports = 'AspNetCore', 'NamedPipes', 'Tcp'
    foreach ($persistence in 'SqliteMemory', 'Sqlite', 'PgSql', 'MySql', 'MsSql') {
        foreach ($transport in $transports) { NewCiTestJob Linux $persistence SystemTextJson $transport Debug }
    }
    foreach ($transport in $transports) {
        $configuration = if ($transport -eq 'AspNetCore') { 'Release' } else { 'Debug' }
        NewCiTestJob Linux SqliteMemory Newtonsoft $transport $configuration
    }
    foreach ($persistence in 'SqliteMemory', 'Sqlite') {
        foreach ($transport in $transports) { NewCiTestJob Windows $persistence SystemTextJson $transport Debug }
    }
}

# What the job is called in the run, and so in the jobs the GitHub API lists for it: the release gate compares the names of
# a run's test jobs with those of the full matrix. A filtered job tests less than the job of the full matrix that it is
# part of, so its name says so.
function NameOfCiTestJob($Job) {
    $test = if ($Job.OperatingSystem -eq 'Windows') { 'Windows Test' } else { 'Test' }
    $name = "$test ($($Job.Persistence):every DI container:$($Job.Serializer):$($Job.Transport))"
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

# The test jobs of the full matrix whose persistence layer, serializer, transport and operating system are each among
# those chosen, with the test filter. An empty choice chooses every value, so with no choices at all this is the full
# matrix.
function SelectCiTestJobs([string]$PersistenceLayers, [string]$Serializers, [string]$Transports, [string]$OperatingSystems, [string]$TestFilter) {
    $theFullMatrix = @(GetTheFullCiMatrix)
    function ValuesOf([string]$Property) { @($theFullMatrix | ForEach-Object $Property | Select-Object -Unique) }

    $persistenceLayersChosen = ParseCiChoice $PersistenceLayers 'persistence layer' (ValuesOf Persistence)
    $serializersChosen = ParseCiChoice $Serializers 'serializer' (ValuesOf Serializer)
    $transportsChosen = ParseCiChoice $Transports 'transport' (ValuesOf Transport)
    $operatingSystemsChosen = ParseCiChoice $OperatingSystems 'operating system' (ValuesOf OperatingSystem)

    function IsChosen($Job) {
        $Job.Persistence -in $persistenceLayersChosen -and $Job.Serializer -in $serializersChosen -and
        $Job.Transport -in $transportsChosen -and $Job.OperatingSystem -in $operatingSystemsChosen
    }

    foreach ($job in $theFullMatrix | Where-Object { IsChosen $_ }) {
        $job.TestFilter = $TestFilter.Trim()
        $job
    }
}
