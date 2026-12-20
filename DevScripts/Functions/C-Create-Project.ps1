# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Create-Project {
    <#
    .SYNOPSIS
    Creates a new project with the proper directory structure and adds it to the solution
    
    .DESCRIPTION
    Creates a new C# project following the Compze flat-layout conventions:
    - Library projects: src/<ProjectName>/<ProjectName>.csproj
    - Test projects: test/<ProjectName>/<ProjectName>.csproj
    - Creates a basic .csproj file
    - Adds it to every .slnx that holds its neighbour, the project whose name shares the most leading parts with its
      name, in the neighbour's solution folder: Compze.Teventive.MemoryImageStateStore.MemoryPack goes beside
      Compze.Teventive.MemoryImageStateStore. A project no solution holds is restored as a NuGet package, which a new one has not.
    - Adds a test project as a project reference of Compze.Tests.CodePolicies, whose code policies inspect only the
      assemblies it loads: its AssemblyScanCoveragePolicy fails for a test project it doesn't reference
    - Runs C-FlexRef-Sync, so FlexRef's properties, conditions and NCrunch solutions include the new project
    
    Test projects are detected by name: contains ".Tests." or ends with ".Tests", "Specifications" (which covers ".Specifications" and ".InternalSpecifications")
    
    .PARAMETER ProjectName
    The full name of the project to create (e.g., "Compze.Wiring" or "Compze.Tests.MyFeature")
    
    .EXAMPLE
    C-Create-Project -ProjectName Compze.Wiring
    Creates a new project at src/Compze.Wiring/Compze.Wiring.csproj
    
    .EXAMPLE
    C-Create-Project -ProjectName Compze.Tests.MyFeature
    Creates a new project at test/Compze.Tests.MyFeature/Compze.Tests.MyFeature.csproj
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectName
    )
    
    $SolutionPath = $script:CompzeSolutionPath
    
    if (-not (Test-Path $SolutionPath)) {
        Write-Error "Solution file not found: $SolutionPath"
        return
    }
    
    # Step 1: Determine if test or library project, and calculate directory path
    $isTest = ($ProjectName -match '\.Tests\.' -or $ProjectName -match '\.Tests$' -or $ProjectName -match 'Specifications$')
    
    if ($isTest) {
        $projectDir = Join-Path $script:CompzeRoot "test" $ProjectName
    } else {
        $projectDir = Join-Path $script:CompzeSrcRoot $ProjectName
    }
    
    # Check if directory already exists
    if (Test-Path $projectDir) {
        $existingCsproj = Get-ChildItem -Path $projectDir -Filter "*.csproj" | Select-Object -First 1
        if ($existingCsproj) {
            Write-Error "Project directory already exists with a .csproj file: $projectDir"
            return
        }
    }
    
    # Step 2: Create the directory
    if (-not (Test-Path $projectDir)) {
        New-Item -ItemType Directory -Path $projectDir -Force | Out-Null
    }
    
    # Step 3: Create the .csproj file
    $csprojPath = Join-Path $projectDir "$ProjectName.csproj"
    if (Test-Path $csprojPath) {
        Write-Error "Project file already exists: $csprojPath"
        return
    }
    
    $csprojContent = @"
<Project Sdk="Microsoft.NET.Sdk">

   <PropertyGroup>
      <Nullable>enable</Nullable>
   </PropertyGroup>

</Project>
"@
    
    Set-Content -Path $csprojPath -Value $csprojContent -NoNewline -Encoding UTF8
    
    # Step 4: Add the project beside its neighbour in every solution that holds it
    Add-ProjectBesideItsNeighbour -ProjectName $ProjectName -ProjectPath ([System.IO.Path]::GetRelativePath($script:CompzeRoot, $csprojPath))

    # Step 5: Have the code policies scan a test project's assembly
    $codePoliciesProject = Join-Path $script:CompzeRoot "test" "Compze.Tests.CodePolicies" "Compze.Tests.CodePolicies.csproj"
    if ($isTest -and (Test-Path $codePoliciesProject)) {
        Add-ProjectReference -CsprojPath $codePoliciesProject -ReferencePath "..\$ProjectName\$ProjectName.csproj"
    }

    # Step 6: Sync FlexRef, which the new project's references and the solutions' NCrunch files need
    C-FlexRef-Sync | Out-Null
}
