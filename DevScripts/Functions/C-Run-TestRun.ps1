# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Run-TestRun {
    <#
    .SYNOPSIS
    Runs a single test run and returns detailed results
    
    .DESCRIPTION
    Executes the test suite once and returns structured information about the results.
    This is a low-level helper function used by C-Test and C-Test-Commit.
    
    .PARAMETER SolutionPath
    Path to the solution to test, or to a solution filter of it, an .slnf file, such as C-Test -Filter gives it
    
    .PARAMETER SingleThreaded
    Runs one test at a time: the test assemblies one after another (MSBuild's -m:1), and within each, no test collections in
    parallel (xUnit's ParallelizeTestCollections=false, as a RunSettings argument, which the VSTest runner honours). Slower
    to start too: MSBuild then goes through the solution's projects one at a time.
    
    .PARAMETER MaxParallelAssemblies
    Runs at most this many test assemblies at once (MSBuild's -m): by default 8, or one for each logical processor on a
    machine with fewer. 0 leaves it to MSBuild, which runs one for each logical processor. Ignored with SingleThreaded.

    .PARAMETER MaxParallelThreads
    Runs at most this many test collections at once within each test assembly (xUnit's MaxParallelThreads, as a RunSettings
    argument): by default 8, or one for each logical processor on a machine with fewer, which is xUnit's own default. 0
    leaves it to xUnit. Ignored with SingleThreaded.

    .PARAMETER TestProcessEnvironmentVariables
    Environment variables for the test processes alone, by name, such as @{ DOTNET_gcServer = '1' }: as RunSettings
    arguments, RunConfiguration.EnvironmentVariables, which VSTest sets in each test host it starts, and which the processes
    a test starts inherit. Not in dotnet test's own environment, which the MSBuild nodes it starts would inherit, and such a
    node may stay to serve later builds.

    .PARAMETER ResultsDirectory
    Moves the run's TRX files into a folder of their own under this folder once counted. By default they are deleted, unless
    a test process crashed: then they are left in the folder they were written to, under the temporary folder.

    .PARAMETER Filter
    Runs only the tests that match this filter, passed to dotnet test --filter, such as "FullyQualifiedName~CQRS.TaggregateStores"

    .PARAMETER TestAssembliesToSkip
    The names of the test assemblies whose tests not to run, without their extension: put on dotnet test's command line as
    the MSBuild property CompzeTestAssembliesToSkip, which the target CompzeSkipTestAssemblyUnchangedSinceItPassed in
    Directory.Build.targets reads. Joined with +, as ChosenCombinations is.

    .PARAMETER ChosenCombinations
    The combinations of pluggable components that C-Test -Combinations wrote into the test projects' copies of
    TestUsingPluggableComponentCombinations. They don't choose anything here: they are put on dotnet test's command line, as
    the MSBuild property CompzeCombinations, which nothing reads, so that a list of the machine's processes shows them.
    Joined with +, since MSBuild takes a comma or a semicolon in -p as the start of another property.

    .PARAMETER DisplayOutput
    Whether to display the test output to the console (default: $true)
    
    .OUTPUTS
    PSCustomObject with properties:
    - TestOutput: Raw test output lines
    - Failed: Number of failed tests
    - Succeeded: Number of passed tests
    - Skipped: Number of tests not run: skipped, or explicit and not requested
    - Executed: Total number of tests, run or not
    - ExitCode: The exit code from dotnet test
    - ElapsedSeconds: Time taken to run tests (rounded to 1 decimal)
    - FailedTests: Array of failed test objects with FullName and DisplayName properties
    - AbortedRuns: Number of test assembly runs that aborted, which report no failed test
    - AssembliesWithNoTestHost: File names of the test assemblies that aborted because no test host could be found for them
    - AssembliesNotFound: File names of the test assemblies dotnet test didn't find, as of a test project that isn't built
    - TestAssemblyRuns: For each test assembly that ran a test or whose test process crashed, its DLL's Path, in lower case
      as the results give it;
      whether it Passed: its test run completed, with no test failing and its test process alive to the end; how many
      FailedTests it had; the Errors its run reported, such as a failed test or its test process crashing; whether its
      TestProcessCrashed, which xUnit's adapter says in the run's output; the Output its TRX file holds as standard output,
      which is what its test process wrote to standard error, among the lines of xUnit's adapter, such as why its test
      process crashed; and its ResultsFile, where its TRX file is stored, or
      nothing when it was deleted
    - OutputOfPassedTests: For each test that passed and wrote to its test output, xUnit's ITestOutputHelper, its
      TestName, as the results give it, and its Output, in lines. dotnet test's console shows only a failed test's.

    .EXAMPLE
    $result = C-Run-TestRun -SolutionPath "C:\Dev\Compze\Compze.AllProjects.slnx"
    if ($result.Failed -gt 0) { Write-Host "Tests failed!" }
    
    .EXAMPLE
    $result = C-Run-TestRun -SolutionPath $solutionPath -SingleThreaded -DisplayOutput:$false
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory = $true)]
        [string]$SolutionPath,
        
        [switch]$SingleThreaded,

        [int]$MaxParallelAssemblies = $script:DefaultMaxParallelTestAssemblies,

        [int]$MaxParallelThreads = $script:DefaultMaxParallelTestThreads,

        [hashtable]$TestProcessEnvironmentVariables = @{},

        [string]$ResultsDirectory,

        [string]$Filter,

        [string[]]$TestAssembliesToSkip,

        [string[]]$ChosenCombinations,

        [bool]$DisplayOutput = $true
    )

    # Run tests and capture output. Each test assembly also writes its results to a TRX file, which the counts are read from:
    # test hosts running side by side can write their summaries onto one console line, which a count from the console misses.
    $runResultsDirectory = Join-Path ([IO.Path]::GetTempPath()) "compze-test-results-$([guid]::NewGuid())"
    $testArguments = @('test', $SolutionPath, '--no-build', '--logger', 'trx', '--results-directory', $runResultsDirectory)
    if ($Filter) {
        $testArguments += @('--filter', $Filter)
    }
    if ($TestAssembliesToSkip) {
        $testArguments += "-p:CompzeTestAssembliesToSkip=$($TestAssembliesToSkip -join '+')"
    }
    if ($ChosenCombinations) {
        $testArguments += "-p:CompzeCombinations=$($ChosenCombinations -join '+')"
    }
    $runSettings = @()
    if ($SingleThreaded) {
        $testArguments += '-m:1'
        $runSettings += 'xUnit.ParallelizeTestCollections=false'
    } else {
        if ($MaxParallelAssemblies -gt 0) { $testArguments += "-m:$MaxParallelAssemblies" }
        if ($MaxParallelThreads -gt 0) { $runSettings += "xUnit.MaxParallelThreads=$MaxParallelThreads" }
    }
    foreach ($variable in $TestProcessEnvironmentVariables.GetEnumerator()) {
        $runSettings += "RunConfiguration.EnvironmentVariables.$($variable.Key)=$($variable.Value)"
    }
    # RunSettings arguments go last, after --.
    if ($runSettings) {
        $testArguments += @('--') + $runSettings
    }
    $stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
    # Each line shows as dotnet test writes it, so that a run elsewhere, such as on threadripper, shows its progress and a stall in
    # its log as they happen; $testOutput holds every line for the counts below.
    dotnet @testArguments 2>&1 | Tee-Object -Variable testOutput | Where-Object { $DisplayOutput } | C-Filter-TestOutput | ForEach-Object { Write-Host $_ }
    $stopwatch.Stop()
    $exitCode = $LASTEXITCODE

    # Count the results
    $failed = 0
    $succeeded = 0
    $skipped = 0
    $executed = 0
    
    # The DLLs of the test assemblies dotnet test ran, as it says when it starts each.
    $testAssemblyFiles = @($testOutput | ForEach-Object { if ("$_" -match '^Test run for (.+\.dll) \(\.NETCoreApp,Version=') { $Matches[1] } })

    # A TRX file's path is read literally: VSTest names a file whose name is taken with a suffix such as "[1]", which a wildcard
    # path would read as a character class.
    $testAssemblyRuns = @()
    $outputOfPassedTests = @()
    if (Test-Path -LiteralPath $runResultsDirectory) {
        foreach ($resultsFile in Get-ChildItem -LiteralPath $runResultsDirectory -Filter *.trx) {
            [xml]$results = Get-Content -LiteralPath $resultsFile.FullName -Raw
            foreach ($result in $results.TestRun.Results.UnitTestResult) {
                $executed++
                switch ($result.outcome) {
                    'Passed' { $succeeded++ }
                    'NotExecuted' { $skipped++ }
                    default { $failed++ }
                }
                $testOutputText = "$($result.Output.StdOut)".TrimEnd()
                if ($result.outcome -eq 'Passed' -and $testOutputText) {
                    $outputOfPassedTests += [PSCustomObject]@{ TestName = $result.testName; Output = @($testOutputText -split '\r?\n') }
                }
            }
            # Each TRX file holds one test assembly's run. Its outcome is Completed only when no test failed and the test process
            # lived to the end: a test process that crashes makes it Failed, though the console's summary for it may read Passed!
            # A crashed test process shows in the console only as [FATAL ERROR] Xunit.Sdk.TestPipelineException; what it wrote
            # to standard error before it ended, such as Environment.FailFast's message and stack and the lines of Compze's
            # default log backend, xUnit's adapter puts in the TRX file's standard output. What a test process writes to
            # standard output appears neither there nor in dotnet test's console output (xUnit v3, adapter 4.0.1).
            $standardOutput = "$($results.TestRun.ResultSummary.Output.StdOut)".TrimEnd()
            $output = if ($standardOutput) { @($standardOutput -split '\r?\n') } else { @() }
            $testProcessCrashed = [bool]($output -match '^\[xUnit\.net [\d:.]+\]\s+Test process crashed with exit code ')
            # A test definition's storage is the DLL's path. A test process that crashes before its first test's result leaves no
            # test definition: then the path is that of the DLL dotnet test ran, of the assembly xUnit's adapter discovered tests in.
            $testDefinition = @($results.TestRun.TestDefinitions.UnitTest)[0]
            $path = if ($testDefinition) {
                $testDefinition.storage
            } elseif ($testProcessCrashed) {
                $discoveredAssembly = @($output | ForEach-Object { if ($_ -match '^\[xUnit\.net [\d:.]+\]\s+Discovering:\s+(.+)$') { $Matches[1].Trim() } })[0]
                $testAssemblyFile = @($testAssemblyFiles | Where-Object { [System.IO.Path]::GetFileNameWithoutExtension($_) -eq $discoveredAssembly })[0]
                if (-not $testAssemblyFile) {
                    throw "A test process crashed, and its test assembly, '$discoveredAssembly', is not among those dotnet test said it ran. Its run's results are in $($resultsFile.FullName)"
                }
                $testAssemblyFile.ToLowerInvariant()
            }
            if ($path) {
                $testAssemblyRuns += [PSCustomObject]@{
                    Path               = $path
                    Passed             = $results.TestRun.ResultSummary.outcome -eq 'Completed'
                    FailedTests        = @($results.TestRun.Results.UnitTestResult | Where-Object { $_.outcome -notin 'Passed', 'NotExecuted' }).Count
                    Errors             = @($results.TestRun.ResultSummary.RunInfos.RunInfo | Where-Object outcome -eq 'Error' | ForEach-Object Text)
                    TestProcessCrashed = $testProcessCrashed
                    Output             = $output
                    ResultsFile        = $resultsFile.FullName
                }
            }
        }

        # A crashed test process's output is shown only in part when it is long, so the TRX files are then left where they are,
        # for the rest of it.
        if ($ResultsDirectory) {
            New-Item -ItemType Directory -Force -Path $ResultsDirectory | Out-Null
            Copy-Item -LiteralPath $runResultsDirectory -Destination $ResultsDirectory -Recurse
            Remove-Item -LiteralPath $runResultsDirectory -Recurse -Force
            $storedResultsDirectory = Join-Path $ResultsDirectory (Split-Path -Leaf $runResultsDirectory)
            $testAssemblyRuns | ForEach-Object { $_.ResultsFile = Join-Path $storedResultsDirectory (Split-Path -Leaf $_.ResultsFile) }
        } elseif (-not ($testAssemblyRuns | Where-Object TestProcessCrashed)) {
            Remove-Item -LiteralPath $runResultsDirectory -Recurse -Force
            $testAssemblyRuns | ForEach-Object { $_.ResultsFile = $null }
        }
    }

    # An aborted test assembly run reports no failed test: its host couldn't start, or crashed.
    $abortedRuns = @($testOutput | Where-Object { "$_" -match '^Test Run Aborted' }).Count
    $assembliesWithNoTestHost = @($testOutput | ForEach-Object { if ("$_" -match "^Could not find testhost for test source '(.+)'\.") { [System.IO.Path]::GetFileName($Matches[1]) } })
    # A test project that isn't built fails the run with no failed test: dotnet test is given --no-build.
    $assembliesNotFound = @($testOutput | ForEach-Object { if ("$_" -match '^The test source file "(.+)" provided was not found\.') { [System.IO.Path]::GetFileName($Matches[1]) } })

    # Extract failed test information
    $failedTests = @()
    if ($failed -gt 0) {
        $failedTests = Get-FailedTestsFromOutput -TestOutput $testOutput
    }
    
    # Return structured result
    return [PSCustomObject]@{
        TestOutput = $testOutput
        Failed = $failed
        Succeeded = $succeeded
        Skipped = $skipped
        Executed = $executed
        ExitCode = $exitCode
        ElapsedSeconds = [math]::Round($stopwatch.Elapsed.TotalSeconds, 1)
        FailedTests = $failedTests
        AbortedRuns = $abortedRuns
        AssembliesWithNoTestHost = $assembliesWithNoTestHost
        AssembliesNotFound = $assembliesNotFound
        TestAssemblyRuns = $testAssemblyRuns
        OutputOfPassedTests = $outputOfPassedTests
    }
}
