# Cost of checking references to nested tevent interfaces

On 2026-12-15, five paired compiles of each specifications csproj gave these times for
`TeventReferenceAnalyzer`, as reported by the C# compiler's `/reportanalyzer`.

| Specifications csproj | Before, median (range) | After, median (range) |
| --- | ---: | ---: |
| Compze.Tessaging.Specifications | 1.778 s (1.560–1.829) | 0.020 s (0.018–0.027) |
| Compze.Teventive.Specifications | 0.331 s (0.177–0.347) | 0.004 s (0.004–0.004) |

The baseline was the Compze.Teventive 0.32.0-alpha analyzer built from `59c1ef804`. A separate dotTrace
sampling profile of the Tessaging compile put all 64 samples inside the analyzer's reference check in
Roslyn's `GetSymbolInfo`. After the change, only identifiers that could refer to a nested interface go through that check.

## Reproducing the comparison

1. Build the solution in Debug and save the baseline analyzer DLL. Build the changed analyzer.
2. Obtain each csproj's `CscCommandLineArgs` from the SDK's MSBuild `Compile` target with
   `ProvideCommandLineArgs=true`, `SkipCompilerExecution=true`, `BuildProjectReferences=false` and
   `ReportAnalyzer=true`. Set `NonExistentFile` to an absent path to make the target return arguments even on a current build.
3. Use those arguments in two response files. Select the corresponding analyzer DLL and redirect the compiler
   outputs to a separate folder for each version. Keep all source files, other analyzers and references identical.
4. In the csproj's folder, run the SDK's `csc.dll` with `dotnet`, `/noconfig` and each response file.
   Read the individual `TeventReferenceAnalyzer` line. Alternate which version runs first in each pair.

The measurements used SDK 11.0.101 on Windows. Each compile ran in a fresh compiler process. Processor
utilization before each pair ranged from 3% to 14%. The figures measure this analyzer's callbacks during a
compile. Whole build time and interactive IDE latency require their own measurements.
