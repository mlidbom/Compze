# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Test {
    <#
    .SYNOPSIS
    Runs Compze tests with proper configuration
    
    .DESCRIPTION
    Runs the full Compze test suite, or with -Filter the tests that match, on the combinations of pluggable components in
    src/TestUsingPluggableComponentCombinations, or with -Combinations on those. By default, builds the whole solution before
    running tests, as C-Build does, with -MaxCpuCount MSBuild nodes.
    Tests run in parallel according to assembly-level attributes by default.

    Skips each test assembly that is unchanged since it passed in this checkout, and lists those it skipped. A test assembly
    is unchanged when its inputs, what it loads when it runs, hash the same as in a run in which it passed: every file in
    its output folder but the PDBs and XML documentation files, among them the copy of TestUsingPluggableComponentCombinations,
    and the environment variables whose names start with COMPZE_, and those it gives the test processes alone, as
    -ServerGc does, and the .NET runtimes installed. An assembly is hashed without what its PDB puts in it, so a changed
    comment changes no input. A skipped test assembly counts as passed: a run of it would run the same code on the same
    inputs. With -Verbose, it says why each recorded test assembly that runs, runs.

    A test project whose tests read outside its output folder says so in its project file. When they read other projects'
    output folders, such as a program they start, it names those projects in CompzeTestsReadTheOutputFolderOf, and their
    output folders' files are among its inputs. Such a project is beside it, or in another of the repository's top-level
    folders, as src\ is beside test\. When they read anything else, such as the repository's source files, it sets
    CompzeTestsReadOutsideTheOutputFolder to true, and always runs.

    It records a test assembly as passed when its test run completed with no test failing and its test process alive to the
    end, in every iteration, and not under -Filter. It forgets one whose run failed, under -Filter too. The record is in the
    checkout's obj folder; Internals/TestAssembliesThatPassed.cs stores it and documents the hash inputs. -All, and -Filter,
    skip nothing for having passed.

    Under -Filter, it runs only the test projects that can hold a test the filter matches: see -Filter.

    When a test process crashes, such as by Environment.FailFast, the console shows only
    [FATAL ERROR] Xunit.Sdk.TestPipelineException. So after the failed tests, it shows what that test process wrote to
    standard error, which says why, such as FailFast's message and stack: with its middle cut when it is long, saying how
    many lines were cut. C-Test then retains the run's TRX files and reports their location.

    When a test process exits leaving files of Compze's testing code behind, files a test left open, such as those of a
    TestingEndpointHost it never disposed, it shows what that test process wrote about them to standard error: each file.

    Sets $LASTEXITCODE to 0 on success and 1 on failure, and reports a failure as an error of its own, so that
    `pwsh -Command "...; C-Test"` exits 1 too. A test run fails when dotnet test does, which includes a test process
    that crashed without reporting a failed test.
    
    .PARAMETER All
    Runs every test assembly, also those unchanged since they passed, which it skips by default

    .PARAMETER NoBuild
    Skip building the solution before running tests (assumes already built)

    .PARAMETER MaxCpuCount
    How many MSBuild nodes the build before the tests uses, and the clean before it: C-Build's -MaxCpuCount. By default 8,
    or one for each logical processor on a machine with fewer. MSBuild retains them for later builds unless the environment
    variable MSBUILDDISABLENODEREUSE is 1. How many test assemblies run at once is -MaxParallelAssemblies.

    .PARAMETER Clean
    Performs a deep clean and build before running tests
    
    .PARAMETER FullGitReset
    Performs a full git reset that removes all untracked files and directories before testing.
    This will backup TestUsingPluggableComponentCombinations before running git clean.
    Requires a clean working tree (no uncommitted changes). Implies -Clean.
    
    .PARAMETER SingleThreadedTesting
    Run tests single-threaded (forces sequential test execution, useful for debugging)

    .PARAMETER MaxParallelAssemblies
    Runs at most this many test assemblies at once (MSBuild's -m): by default 8, or one for each logical processor on a
    machine with fewer. 0 leaves it to MSBuild, which runs one for each logical processor. On a machine with 32, a run
    takes no longer with 8 at once than with 16 or 32, since the slowest test assembly takes most of it, and uses less
    processor time: dev_docs/msbuild-node-counts-of-builds-and-test-runs.md has the measurements.

    .PARAMETER MaxParallelThreads
    Runs at most this many test collections at once within each test assembly (xUnit's MaxParallelThreads): by default 8,
    or one for each logical processor on a machine with fewer, which is xUnit's own default. 0 leaves it to xUnit.

    With 8 test assemblies at once, 8 rather than one for each of a machine's 32 logical processors cut a run's processor
    time by 18% at the same wall time: dev_docs/msbuild-node-counts-of-builds-and-test-runs.md has the measurements. And
    MySQL's DDL is bound by its syncs to disk, and its throughput stops rising at about 8 statements at once: with a test
    class per logical processor, the DbPool's resets of its databases take seconds, tests run past their reservations, and
    two runs at once exhaust the server's connections. DbPool's MySQL measurements established this limit (2026-11-27).

    .PARAMETER ServerGc
    Runs the test processes on server GC instead of workstation GC, with no rebuild: gives them DOTNET_gcServer=1 through
    dotnet test's RunSettings, RunConfiguration.EnvironmentVariables. dotnet test itself, and the MSBuild nodes it starts,
    which may stay to serve later builds, retain workstation GC. C-Get-ServerGcThreads shows which a running process has.

    On a machine with 32 logical processors, whole-suite runs took about 4% less wall time on server GC, at the same processor
    time and with a third more peak memory, 2.46 GB against 1.85 GB for all the run's processes at once; on CI's runners, no
    change showed beyond their own variation (2026-12-09). So it isn't the default. The measurements, and the script that
    made them, are in dev_docs/Misc-Exploration/server-gc-for-the-test-processes/.

    The GC is among a test assembly's inputs: one that passed on workstation GC runs again on server GC, and the other way round.

    .PARAMETER KeepResultsIn
    Stores each test run's TRX files, the test results with each failure's message and stack trace, in a folder of its own
    under this folder. By default they are deleted once counted, unless a test process crashed: then they are left under
    the temporary folder, and it says where. A relative path is relative to the current folder.

    .PARAMETER ShowOutput
    Shows, after each test run, what each test that passed wrote to its test output, xUnit's ITestOutputHelper, such as
    a performance test's measurements: dotnet test's console shows only a failed test's. Meant for a run with -Filter:
    what Compze logs during a test goes to its test output too, so a run of the whole suite would show a great deal.

    .PARAMETER Iterations
    Run the test suite multiple times and display a summary of results across all iterations

    .PARAMETER Combinations
    Runs the tests on these combinations of pluggable components instead of those in
    src/TestUsingPluggableComponentCombinations: one or more, each written as a line of that file, such as
    'MsSql:Microsoft:NamedPipes'. A * stands for every value of its dimension: '*:Microsoft:NamedPipes'.

    The tests read the copy of that file that the build puts in each test project's output folder. So after building, it
    writes the combinations into every copy, and once the run is over restores each copy to exactly what it was, also when
    the run fails or is interrupted. The file itself is never changed, and it works with -NoBuild too. A run killed before
    it restores the copies leaves a record of them, and the next C-Test or C-Build restores them from it.

    They are also put on the command line of the dotnet test it starts, as the MSBuild property CompzeCombinations, which
    nothing reads: a list of the machine's processes then shows which combinations a run uses, whatever shell started it.

    .PARAMETER Filter
    Runs only the tests that match this filter, passed to dotnet test --filter, such as "FullyQualifiedName~CQRS.TaggregateStores".
    A filter that matches no test fails the run.

    Starts only the test hosts of the test projects that can hold a test the filter matches, and lists those projects:
    dotnet test is given a solution filter of them alone, which starts no test host, nor MSBuild node, for the others. A
    test project can hold a matching test when its built assembly holds a class and a method whose names, as
    <class>.<method>, the filter can match. That is how xUnit names a test, with a + between a nested class and the class
    it is nested in, as in FullyQualifiedName~Given_a_thing+when_it_moves. A method counts whether the class declares it or
    inherits it. A condition on anything but FullyQualifiedName, such as a trait, may hold in any test project, and a filter
    it can't read runs them all. With -Verbose, it says why each runs. Internals/TestProjectsAFilterCanMatch.cs says
    exactly how it reads a filter.

    A project that isn't built, as with -NoBuild after building only some projects, can't run its tests: it lists the
    test projects not built, those in a folder named test, and runs those that are. When no built test project can hold a test the filter matches, the run
    fails, saying so.

    .PARAMETER WhatIf
    Shows what would be deleted by git clean without actually deleting anything (only applies with -FullGitReset).
    
    .EXAMPLE
    C-Test
    Builds, then runs the tests of every test assembly that isn't unchanged since it passed (parallel)

    .EXAMPLE
    C-Test -All
    Builds then runs all tests (parallel)

    .EXAMPLE
    C-Test -NoBuild
    Runs the tests without building (parallel)
    
    .EXAMPLE
    C-Test -Clean
    Cleans, builds, then runs the tests (parallel)
    
    .EXAMPLE
    C-Test -FullGitReset
    Performs full git clean, builds, then runs the tests (parallel)
    
    .EXAMPLE
    C-Test -FullGitReset -WhatIf
    Shows what would be deleted by git clean without actually deleting anything
    
    .EXAMPLE
    C-Test -SingleThreadedTesting
    Builds then runs the tests single-threaded (for debugging)
    
    .EXAMPLE
    C-Test -NoBuild -SingleThreadedTesting
    Runs the tests single-threaded without building (for debugging)
    
    .EXAMPLE
    C-Test -Iterations 10
    Runs the test suite 10 times and displays a summary of results

    .EXAMPLE
    C-Test -All -ServerGc
    Builds, then runs all tests with the test processes on server GC. Followed by C-Test -NoBuild -All, it compares the two
    GCs on the same build.

    .EXAMPLE
    C-Test -Combinations 'PgSql:Microsoft:NamedPipes' -Filter "FullyQualifiedName~CQRS.TaggregateStores"
    Builds, then runs the taggregate store tests on PostgreSQL only

    .EXAMPLE
    C-Test -NoBuild -Filter "FullyQualifiedName~ExactlyOnceThroughputPerformanceTests" -ShowOutput
    Runs the exactly-once throughput tests, without building, and shows the rate each measured

    .EXAMPLE
    C-Test -NoBuild -Combinations 'MsSql:Microsoft:NamedPipes', 'MySql:Microsoft:NamedPipes'
    Runs the tests, without building, on SQL Server and on MySQL
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param(
        [switch]$All,
        [switch]$NoBuild,
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount,
        [switch]$Clean,
        [switch]$FullGitReset,
        [switch]$SingleThreadedTesting,
        [int]$MaxParallelAssemblies = $script:DefaultMaxParallelTestAssemblies,
        [int]$MaxParallelThreads = $script:DefaultMaxParallelTestThreads,
        [switch]$ServerGc,
        [string]$KeepResultsIn,
        [switch]$ShowOutput,
        [int]$Iterations = 1,
        [string[]]$Combinations,
        [string]$Filter
    )
    
    # Array to store results from each iteration
    $iterationResults = @()
    $allFailedTests = @()
    # Under -Filter, the solution with only the test projects that can hold a test the filter matches.
    $solutionFilter = $null
    $testProcessEnvironmentVariables = if ($ServerGc) { @{ DOTNET_gcServer = '1' } } else { @{} }

    # Default to stress-test-only mode for performance tests (skip timing assertions, continue stress testing)
    if (-not $env:COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY) {
        $env:COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY = "true"
    }

    # Relative to the caller's folder, before the Push-Location below.
    if ($KeepResultsIn) {
        $KeepResultsIn = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($KeepResultsIn)
    }

    Push-Location $script:CompzeSrcRoot
    try {
        Restore-CombinationsFileCopies -WarnIfAnyAreRestored

        # Build and validate
        if (-not (Invoke-BuildWithValidation -NoBuild:$NoBuild -Clean:$Clean -FullGitReset:$FullGitReset -MaxCpuCount $MaxCpuCount)) {
            if ($LASTEXITCODE -ne 0) {
                Write-CommandFailure -Command $PSCmdlet -Message "The build failed, so no tests ran."
            }
            return
        }

        if ($Combinations) {
            Set-CombinationsFileCopies -Combinations $Combinations
        }

        # After the combinations are written into the copies, which are among the inputs. Decided once, for every iteration.
        $testAssembliesToSkip = @()
        if (-not $All -and -not $Filter) {
            $comparisons = Compare-TestAssembliesWithTheirLastPass -TestProcessEnvironmentVariables $testProcessEnvironmentVariables
            $testAssembliesToSkip = @($comparisons | Where-Object Unchanged | Sort-Object Name)
            $comparisons | Where-Object { -not $_.Unchanged } | ForEach-Object { Write-Verbose "$($_.Name) runs: $($_.WhyItRuns)" }
            if ($testAssembliesToSkip) {
                Write-Host "Skipped $($testAssembliesToSkip.Count) test assemblies, unchanged since they passed (-All runs them): $($testAssembliesToSkip.Name -join ', ')" -ForegroundColor DarkGray
            }
        }

        # After the build, since it reads the built assemblies.
        $aboutTheProjectsNotBuilt = ''
        if ($Filter) {
            $projectsTheFilterCanMatch = Get-TestProjectsAFilterCanMatch -Filter $Filter
            $testProjectsNotBuilt = @($projectsTheFilterCanMatch.NamesOfTheTestProjectsNotBuilt)
            if ($testProjectsNotBuilt) {
                Write-Host "Test projects not built, so not run: $($testProjectsNotBuilt -join ', ')" -ForegroundColor Yellow
                $aboutTheProjectsNotBuilt = ", and the test projects listed above as not built can't run their tests: build them$(if ($NoBuild) { ', or run C-Test without -NoBuild' })"
            }
            if (-not $projectsTheFilterCanMatch.Projects) {
                Write-CommandFailure -Command $PSCmdlet -Message "The filter $Filter matched no test: no built test project holds a class and method of a name it matches$aboutTheProjectsNotBuilt."
                return
            }
            if ($projectsTheFilterCanMatch.WhyEveryBuiltProjectRuns) {
                Write-Verbose "Every built project runs: $($projectsTheFilterCanMatch.WhyEveryBuiltProjectRuns)"
            } else {
                $projectsTheFilterCanMatch.Projects | ForEach-Object { Write-Verbose "$($_.Name) runs: $($_.WhyItRuns)" }
                Write-Host "Runs the test projects the filter can match: $($projectsTheFilterCanMatch.Projects.Name -join ', ')" -ForegroundColor DarkGray
            }
            $solutionFilter = New-SolutionFilter -Projects $projectsTheFilterCanMatch.Projects.Path
        }
        $solutionToTest = if ($solutionFilter) { $solutionFilter } else { $script:CompzeSolutionPath }

        # Run tests for each iteration
        for ($i = 1; $i -le $Iterations; $i++) {
            if ($Iterations -gt 1) {
                Write-Host "`n=== Running test iteration $i of $Iterations ===" -ForegroundColor Cyan
            }

            # Run tests
            $testRunResult = C-Run-TestRun -SolutionPath $solutionToTest -SingleThreaded:$SingleThreadedTesting -MaxParallelAssemblies $MaxParallelAssemblies -MaxParallelThreads $MaxParallelThreads -TestProcessEnvironmentVariables $testProcessEnvironmentVariables -KeepResultsIn $KeepResultsIn -Filter $Filter -TestAssembliesToSkip $testAssembliesToSkip.Name -ChosenCombinations $Combinations
            
            # Collect failed tests from this iteration
            if ($testRunResult.FailedTests -and $testRunResult.FailedTests.Count -gt 0) {
                $allFailedTests += $testRunResult.FailedTests
            }
            
            # Add iteration number to result
            $result = $testRunResult | Add-Member -NotePropertyName Iteration -NotePropertyValue $i -PassThru
            
            if ($ShowOutput) {
                Show-OutputOfPassedTests -OutputOfPassedTests $result.OutputOfPassedTests
            }

            # Display iteration summary
            $cumulativeFailures = ($iterationResults + $result | Measure-Object -Property Failed -Sum).Sum
            Show-TestIterationSummary -IterationNumber $i -TotalIterations $Iterations -Failed $result.Failed -Passed $result.Succeeded -Skipped $result.Skipped -Total $result.Executed -CumulativeFailures $cumulativeFailures -ElapsedSeconds $result.ElapsedSeconds
            
            # Display failed tests from this iteration if any
            if ($result.Failed -gt 0 -and $result.FailedTests.Count -gt 0) {
                Show-FailedTestsSummary -FailedTests $result.FailedTests
            }
            Show-OutputOfCrashedTestProcesses -TestAssemblyRuns $result.TestAssemblyRuns
            Show-FilesTestProcessesLeftBehind -TestAssemblyRuns $result.TestAssemblyRuns

            $iterationResults += $result
        }

        # Before the copies of the combinations are restored, since they are among the inputs recorded.
        $runsByTestAssembly = @($iterationResults | ForEach-Object { $_.TestAssemblyRuns }) | Group-Object Path
        $failedTestAssemblies = @($runsByTestAssembly | Where-Object { $_.Group | Where-Object { -not $_.Passed } } | ForEach-Object Name)
        $passedTestAssemblies = if ($Filter) { @() } else { @($runsByTestAssembly | Where-Object { @($_.Group | Where-Object Passed).Count -eq $Iterations } | ForEach-Object Name) }
        if ($passedTestAssemblies -or $failedTestAssemblies) {
            Update-TestAssembliesThatPassedRecord -Passed $passedTestAssemblies -Failed $failedTestAssemblies -TestProcessEnvironmentVariables $testProcessEnvironmentVariables
        }

        # Display summary if multiple iterations
        if ($Iterations -gt 1) {
            Write-Host "`n=== Test Iteration Summary ===" -ForegroundColor Cyan
            foreach ($result in $iterationResults) {
                $runNumber = $result.Iteration.ToString().PadLeft(2, '0')
                $status = if ($result.ExitCode -eq 0) { "SUCCESS" } else { "FAILURE" }
                $statusColor = if ($result.ExitCode -eq 0) { "Green" } else { "Red" }
                
                Write-Host "Run $runNumber`: " -NoNewline
                Write-Host "executed: $($result.Executed), " -NoNewline
                Write-Host "failed: $($result.Failed), " -NoNewline -ForegroundColor $(if ($result.Failed -gt 0) { "Red" } else { "White" })
                Write-Host "succeeded: $($result.Succeeded), " -NoNewline -ForegroundColor Green
                Write-Host "skipped: $($result.Skipped) - " -NoNewline
                Write-Host $status -ForegroundColor $statusColor
            }
            
            $successfulRuns = ($iterationResults | Where-Object { $_.ExitCode -eq 0 }).Count
            $failedRuns = ($iterationResults | Where-Object { $_.ExitCode -ne 0 }).Count
            
            Write-Host "`nRan $Iterations test runs. " -NoNewline
            Write-Host "$successfulRuns succeeded" -NoNewline -ForegroundColor Green
            Write-Host ", " -NoNewline
            Write-Host "$failedRuns failed" -ForegroundColor $(if ($failedRuns -gt 0) { "Red" } else { "Green" })
            
            # Show summary of all unique failed tests across all iterations
            if ($allFailedTests.Count -gt 0) {
                Write-Host "`n=== All Unique Failed Tests Across All Iterations ===" -ForegroundColor Red
                $uniqueFailedTests = $allFailedTests | Select-Object -Property FullName -Unique
                foreach ($test in $uniqueFailedTests) {
                    Write-Host $test.FullName -ForegroundColor Red
                }
                Write-Host "`nTotal unique failed tests: $($uniqueFailedTests.Count)" -ForegroundColor Red
            }
        }
        
        # A test run fails when dotnet test does: also when a test process crashes without reporting a failed test.
        $failedRuns = @($iterationResults | Where-Object { $_.ExitCode -ne 0 })
        $totalFailedTests = ($iterationResults | Measure-Object -Property Failed -Sum).Sum
        # A test process that crashes in the first test it runs reports no test, though the filter matched it.
        $aTestProcessCrashed = [bool]($iterationResults | ForEach-Object { $_.TestAssemblyRuns } | Where-Object TestProcessCrashed)
        if ($Filter -and -not $aTestProcessCrashed -and ($iterationResults | Measure-Object -Property Executed -Sum).Sum -eq 0) {
            Write-CommandFailure -Command $PSCmdlet -Message "The filter $Filter matched no test$(if ($aboutTheProjectsNotBuilt) { ' in the built test projects' })$aboutTheProjectsNotBuilt."
        } elseif ($failedRuns.Count -gt 0) {
            Write-CommandFailure -Command $PSCmdlet -Message "$($failedRuns.Count) of $Iterations test run(s) failed, with $totalFailedTests failed test(s)$(Get-FailuresWithNoFailedTestDescription -TestRunResults $iterationResults)."
        } else {
            $global:LASTEXITCODE = 0
        }
    } finally {
        # Also when the run failed, or was interrupted with Ctrl+C. A killed run leaves the record for the next C-Test or C-Build.
        Restore-CombinationsFileCopies
        if ($solutionFilter) { Remove-Item -LiteralPath $solutionFilter }
        Pop-Location
    }
}
