---
name: ncrunch-flexref-assets-context
description: NCrunch builds break with bizarre missing-namespace errors when obj/project.assets.json was restored outside the solution context NCrunch uses
metadata: 
  node_type: memory
  type: project
  originSessionId: ccfeb39f-048a-4567-84bb-e191fd0227ca
---

**Since 2026-12-24 `Compze.AllProjects.slnx` is Compze's only solution,** and its NCrunch configuration sets no
`UsePackageReference_*` property, so the mismatch below can't come from Compze's own solutions any more. It was seen with
`Compze.Core.slnx`, since deleted, and would return with any solution that leaves projects out.

NCrunch (console tool or IDE engine) builds with **package restore disabled** and copies each project's
`obj/project.assets.json` into its workspace as-is. FlexRef makes the assets **solution-context-dependent**:
`dotnet build <some>.csproj` (no solution) restores every flex reference as ProjectReference, while the
Compze.Core NCrunch config (`CustomBuildProperties` in `Compze.Core.v3.ncrunchsolution`) forced
`UsePackageReference_Compze_*=true` for the utils. Mismatched assets make NCrunch builds fail with bizarre
errors like "The type or namespace name 'SystemCE' does not exist in the namespace 'Compze'" in projects you
never touched.

**Why:** assets say ProjectReference, build properties say PackageReference — the references resolve to nothing.

**How to apply:** before an NCrunch run, restore in the context of the solution NCrunch runs:
`dotnet restore Compze.AllProjects.slnx`. To scope an NCrunch console run to specific tests, add
a temporary engine mode to the `.v3.ncrunchsolution` with
`<TestsToExecuteAutomatically>FullNameMatchesRegex 'pattern'</TestsToExecuteAutomatically>` (condition names
like FullNameMatchesRegex/ProjectNameMatchesRegex are undocumented; extracted from nCrunch.Client.dll) and run
with `/E "<mode name>"`; expect exit code 5 "TestsNotRun" for the filtered-out rest. Engine-mode filters cannot
be overridden on the command line.
