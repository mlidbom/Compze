function Get-TestProjectsAFilterCanMatch {
    <#
    .SYNOPSIS
    The projects of the solution that can hold a test a dotnet test filter matches: under -Filter, C-Test runs those alone

    .DESCRIPTION
    A project can hold a test the filter matches when its built assembly holds a class and a method whose names, as
    <class>.<method>, the filter can match: xUnit names a test so, with a + between a nested class and the class it is
    nested in. A method counts whether the class declares it or inherits it, as a test class may inherit every test it
    has from a package's class. A condition on anything but FullyQualifiedName, such as a trait, may hold in any project.
    Internals/TestProjectsAFilterCanMatch.cs, which dotnet run builds the first time, says exactly how it reads a filter
    and an assembly.

    It errs on the side of running: a project it can't read runs. Whether a project is a test project only MSBuild can
    determine, so a project that isn't one runs too when its names match: dotnet test starts no test host for it.

    A project that isn't built doesn't run, since C-Test's dotnet test doesn't build: it has no assembly in
    bin/Debug/<target framework>. Nor does a project the solution doesn't build, such as one that only shows files in the
    IDE.

    .PARAMETER Filter
    The filter, as dotnet test --filter takes it, such as "FullyQualifiedName~CQRS.TaggregateStores"

    .OUTPUTS
    PSCustomObject with properties:
    - WhyEveryBuiltProjectRuns: when it can't read the filter, why; then Projects holds every built project
    - Projects: for each built project that can hold a test the filter matches, its Path as the solution gives it, its
      Name, and WhyItRuns
    - NamesOfTheTestProjectsNotBuilt: the names of the test projects the solution builds that aren't built, whose tests
      can't run: those in a folder named test, where Compze's test projects reside
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$Filter
    )

    # Standard error is captured too, for the reason a failure gives; standard output alone is the JSON.
    $output = dotnet run --file (Join-Path $PSScriptRoot 'TestProjectsAFilterCanMatch.cs') -- match $script:CompzeSolutionPath $Filter 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Finding the test projects the filter $Filter can match failed:`n$(($output | ForEach-Object { "$_" }) -join "`n")"
    }
    return (@($output | Where-Object { $_ -isnot [System.Management.Automation.ErrorRecord] }) -join "`n") | ConvertFrom-Json
}
