---
name: ncrunch-needs-a-restore-first
description: NCrunch builds with package restore disabled, so an obj/project.assets.json that is missing or outdated gives bizarre missing-namespace errors; how to scope an NCrunch console run to chosen tests
metadata: 
  node_type: memory
  type: project
  originSessionId: ccfeb39f-048a-4567-84bb-e191fd0227ca
---

NCrunch (console tool or IDE engine) builds with **package restore disabled** and copies each project's
`obj/project.assets.json` into its workspace as-is. When that file doesn't match the project's references, the build
fails with bizarre errors like "The type or namespace name 'SystemCE' does not exist in the namespace 'Compze'" in
projects you never touched.

**How to apply:** before an NCrunch run, restore the solution NCrunch runs:
`dotnet restore Compze.AllProjects.slnx`. To scope an NCrunch console run to specific tests, add
a temporary engine mode to the `.v3.ncrunchsolution` with
`<TestsToExecuteAutomatically>FullNameMatchesRegex 'pattern'</TestsToExecuteAutomatically>` (condition names
like FullNameMatchesRegex/ProjectNameMatchesRegex are undocumented; extracted from nCrunch.Client.dll) and run
with `/E "<mode name>"`; expect exit code 5 "TestsNotRun" for the filtered-out rest. Engine-mode filters cannot
be overridden on the command line.
