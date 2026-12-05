# DevScripts

The repo's PowerShell command module. **It must be imported before any `C-*` command works:**

```powershell
Import-Module <repo>/DevScripts/Compze.psm1 -DisableNameChecking
```

Discover all commands: `C-Get-Commands` or `C-<Tab>` in PowerShell.

## Key commands

| Command | Purpose |
|---------|---------|
| `C-Test` | Build + run the tests, skipping each test assembly unchanged since it passed (`-All` runs all); `-Filter` for a subset, `-Combinations` for chosen pluggable components |
| `C-Build` | Build the solution, and count the warnings in every project, compiled or not |
| `C-Build-Website` | Build the website with DocFX; fails, listing them, on any DocFX warning |
| `C-Clean` | Deep clean the solution |
| `C-Create-Project` | Create new projects with proper structure |
| `C-Delete-Project` | Delete a project |
| `C-Rename-Project` | Rename a project |
| `C-Split-Project` | Split a project into multiple |
| `C-Merge-Project` | Merge projects |
| `C-Export-ProjectsWithHistory` | Copy projects, with their history and release tags, into a repository of their own |
| `C-Replace-ProjectsWithPackages` | Delete projects that moved out, and have their users take the packages released from there |
| `C-FlexRef-Sync` | Sync FlexRef infrastructure after reference changes |
| `C-Validate-SolutionStructure` | Validate solution structure |
| `C-Acknowledge-UnreleasedChanges` | Record that packages' changes since their release ship nothing a consumer sees, so a release may leave them behind |
| `C-Prepare-Release` | Bump versions, split changelogs and add dependency floors lines for the next release |
| `C-Publish-TrialBuild -Label <label>` | Publish a numbered build of the branch's changed packages and required dependents to the local pending-release feed |
| `C-Remove-TrialBuild -Label <label>` | Remove every build of the label from the pending-release feed and NuGet global packages folder |
| `C-SimulateRelease` | Check a prepared release as the release workflow will, publishing nothing |
| `C-Measure-Command` | Time a command line, with the processor time the rest of the machine used meanwhile |
| `C-Compare-Commands` | Compare how long command lines take, counting only the runs the rest of the machine left undisturbed |
