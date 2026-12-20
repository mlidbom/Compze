# Development and CI scripts

[renaming-drive-scripts](pow:8241ee0cfcea5b28be9934088beff454) follows the [term sheet](../term-sheet.md).

## Development commands

- **Store** TRX files, input hashes and compiler warnings. **Cache** job logs.
- **Retain** files after a run and MSBuild nodes between builds. **Preserve** formatting and line endings.
- **Distinguish** overloads and failure outcomes. **Report** results. A filter **matches** tests.
- A command **rejects** a request. A lab guest **responds** to requests. A check **retries** on failure.
- The lab uses a **static address**. A client **discovers** an endpoint through the registry.

Command spellings, parameters, generated csproj text, stored records and parsed output stay unchanged.

## CI

- A **coverage search** finds an earlier full CI run covering the commit. A **partial run** cannot verify a commit.
- GitHub returns a **response**. The wait **polls** the run and **retries** failed reads.
- The runner **stores** dumps as artifacts and **preserves** load samples when recording stops.

## Script scenarios

A **post-command check** runs FlexRef sync, the csproj check and a build. **Build files** here are
csprojs, solutions and Directory.Build.props files. The **coverage job results** include a pending
run ID when the current run must wait.

| Before | After |
|---|---|
| `ProgramRun.Of` | `ProgramRun.Run` |
| `ScenarioSpecification.RunTheScenario` | `ScenarioSpecification.RunScenario` |
| `RepositorySnapshot.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps` | `RepositorySnapshot.GetBuildFileLineEndings` |
| `RepositorySnapshot.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark` | `RepositorySnapshot.GetBuildFilesWithByteOrderMark` |
| `RepositorySnapshot.FilesThatDifferFrom` | `RepositorySnapshot.GetChangedFiles` |
| `ScenarioRepository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps` | `ScenarioRepository.ConvertBuildFilesToCrlf` |
| `DevScripts.Specifications.Scenarios.ScenarioRepository.RunDevScriptsCommandThatMustSucceed` | `DevScripts.Specifications.Scenarios.ScenarioRepository.RunRequiredDevScriptsCommand` |
| `ScenarioRepository.BuildTheSolution` | `ScenarioRepository.BuildSolution` |
| `ScenarioSproj.UsesTheInternalsOf` | `ScenarioSproj.UsesInternalsOf` |
| `CommandOutcome.TheScenarioDidNotCheckTheRepository` | `CommandOutcome.CreateMissingRepositoryCheckException` |
| `Scenarios.ChecksTheRepositoryAfterTheCommandAttribute` | `Scenarios.VerifyRepositoryAfterCommandAttribute` |
| `Scenarios.ToolRunAfterTheCommand` | `Scenarios.PostCommandToolRun` |
| `When_the_checkout_has_no_shared_catalog.and_the_developer_asks_to_verify_the_links` | `When_the_checkout_has_no_shared_catalog.and_the_developer_requests_link_verification` |
| `and_a_symlink_is_a_plain_file.it_refuses_to_build_and_identifies_the_link` | `and_a_symlink_is_a_plain_file.it_rejects_the_build_and_identifies_the_link` |
| `When_copying_a_FlexRef_pair_and_a_plain_reference.the_package_half_keeps_its_condition_and_version` | `When_copying_a_FlexRef_pair_and_a_plain_reference.the_package_half_retains_its_condition_and_version` |
| `When_copying_a_FlexRef_pair_and_a_plain_reference.the_project_half_keeps_its_condition_and_points_to_the_same_csproj_from_the_target` | `When_copying_a_FlexRef_pair_and_a_plain_reference.the_project_half_retains_its_condition_and_points_to_the_same_csproj_from_the_target` |
| `When_copying_a_FlexRef_pair_and_a_plain_reference.the_plain_package_reference_keeps_its_metadata_in_an_unconditional_item_group` | `When_copying_a_FlexRef_pair_and_a_plain_reference.the_plain_package_reference_retains_its_metadata_in_an_unconditional_item_group` |
| `When_a_library_is_created_whose_name_extends_another_s.and_its_files_have_CRLF_line_endings.the_files_it_had_keep_their_CRLF_line_endings` | `When_a_library_is_created_whose_name_extends_another_s.and_its_files_have_CRLF_line_endings.the_files_it_had_retain_their_CRLF_line_endings` |
| `and_no_sproj_shares_more_than_the_first_part_of_its_name.Compze_AllProjects_slnx_keeps_its_LF_line_endings` | `and_no_sproj_shares_more_than_the_first_part_of_its_name.Compze_AllProjects_slnx_retains_its_LF_line_endings` |
| `and_a_sproj_has_its_name_already.it_refuses_naming_the_folder_that_has_it` | `and_a_sproj_has_its_name_already.it_rejects_the_command_naming_the_folder_that_has_it` |
| `When_a_library_that_another_references_is_deleted.the_sproj_that_referenced_it_keeps_its_other_flex_reference` | `When_a_library_that_another_references_is_deleted.the_sproj_that_referenced_it_retains_its_other_flex_reference` |
| `When_a_library_that_another_references_is_deleted.the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings` | `When_a_library_that_another_references_is_deleted.the_project_files_solutions_and_Directory_Build_props_retain_their_LF_line_endings` |
| `When_a_library_that_another_references_is_deleted.and_its_files_have_CRLF_line_endings.the_project_files_solutions_and_Directory_Build_props_keep_their_CRLF_line_endings` | `When_a_library_that_another_references_is_deleted.and_its_files_have_CRLF_line_endings.the_project_files_solutions_and_Directory_Build_props_retain_their_CRLF_line_endings` |
| `When_a_library_has_a_docs_folder_and_a_flex_reference.the_library_s_project_file_keeps_its_LF_line_endings` | `When_a_library_has_a_docs_folder_and_a_flex_reference.the_library_s_project_file_retains_its_LF_line_endings` |
| `and_its_project_file_has_CRLF_line_endings.the_library_s_project_file_keeps_its_CRLF_line_endings` | `and_its_project_file_has_CRLF_line_endings.the_library_s_project_file_retains_its_CRLF_line_endings` |
| `When_a_library_is_merged_into_the_library_its_name_extends.the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings` | `When_a_library_is_merged_into_the_library_its_name_extends.the_project_files_solutions_and_Directory_Build_props_retain_their_LF_line_endings` |
| `When_a_library_is_merged_into_the_library_its_name_extends.and_its_files_have_CRLF_line_endings.the_project_files_solutions_and_Directory_Build_props_keep_their_CRLF_line_endings` | `When_a_library_is_merged_into_the_library_its_name_extends.and_its_files_have_CRLF_line_endings.the_project_files_solutions_and_Directory_Build_props_retain_their_CRLF_line_endings` |
| `and_a_file_of_its_would_overwrite_one_of_the_library_s.it_refuses_naming_the_file` | `and_a_file_of_its_would_overwrite_one_of_the_library_s.it_rejects_the_command_naming_the_file` |
| `When_a_library_that_others_reference_is_renamed.its_code_keeps_its_namespace` | `When_a_library_that_others_reference_is_renamed.its_code_retains_its_namespace` |
| `When_a_library_that_others_reference_is_renamed.a_sproj_whose_name_begins_with_its_name_keeps_its_name` | `When_a_library_that_others_reference_is_renamed.a_sproj_whose_name_begins_with_its_name_retains_its_name` |
| `When_a_library_that_others_reference_is_renamed.the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings` | `When_a_library_that_others_reference_is_renamed.the_project_files_solutions_and_Directory_Build_props_retain_their_LF_line_endings` |
| `When_a_library_that_others_reference_is_renamed.and_its_files_have_CRLF_line_endings.the_project_files_solutions_and_Directory_Build_props_keep_their_CRLF_line_endings` | `When_a_library_that_others_reference_is_renamed.and_its_files_have_CRLF_line_endings.the_project_files_solutions_and_Directory_Build_props_retain_their_CRLF_line_endings` |
| `and_a_sproj_has_the_new_name_already.it_refuses_naming_the_folder_that_has_the_name` | `and_a_sproj_has_the_new_name_already.it_rejects_the_command_naming_the_folder_that_has_the_name` |
| `When_a_library_is_split.the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings` | `When_a_library_is_split.the_project_files_solutions_and_Directory_Build_props_retain_their_LF_line_endings` |
| `When_a_library_is_split.and_its_files_have_CRLF_line_endings.the_files_it_had_keep_their_CRLF_line_endings` | `When_a_library_is_split.and_its_files_have_CRLF_line_endings.the_files_it_had_retain_their_CRLF_line_endings` |
| `but_the_earlier_build_warned.it_refuses_verification_because_of_the_warning` | `but_the_earlier_build_warned.it_rejects_verification_because_of_the_warning` |
| `CiCoverageSpecification.UrlOfRun` | `CiCoverageSpecification.GetRunUrl` |
| `When_an_earlier_CI_run_of_the_commit_has_passed.the_look_names_the_run_that_passed` | `When_an_earlier_CI_run_of_the_commit_has_passed.the_coverage_search_names_the_run_that_passed` |
| `and_a_later_CI_run_of_a_commit_the_same_to_CI_is_still_running.the_look_names_the_run_that_passed_rather_than_the_one_still_running` | `and_a_later_CI_run_of_a_commit_the_same_to_CI_is_still_running.the_coverage_search_names_the_run_that_passed_rather_than_the_one_still_running` |
| `When_an_earlier_CI_run_of_the_commit_is_still_running.the_look_says_that_the_run_waits_for_it` | `When_an_earlier_CI_run_of_the_commit_is_still_running.the_coverage_search_says_that_the_run_waits_for_it` |
| `When_a_release_makes_constructors_nonpublic.it_keeps_the_declared_constructor_distinct_from_an_implicit_one` | `When_a_release_makes_constructors_nonpublic.it_distinguishes_the_declared_constructor_from_an_implicit_one` |
| `GitHubStandIn.MapTheCiRunsOfGitHubsApi` | `GitHubStandIn.MapCiRunRoutes` |
| `GitHubStandIn.RunOf` | `GitHubStandIn.FindRun` |
| `ScenarioCiRun.CompleteAfterItsFirstReadWhileRunning` | `ScenarioCiRun.CompleteAfterFirstRunRequest` |
| `ScenarioCiRun.AsGitHubStatesIt` | `ScenarioCiRun.CreateRunResponse` |
| `ScenarioCiRun.ReadTheTestJobsOfAFullRun` | `ScenarioCiRun.ReadFullMatrixJobNames` |
| `ScenarioRepository.RunTheFirstJobsOfACiRun` | `ScenarioRepository.RunCiCoverageJobs` |
| `ScenarioRepository.PrepareTheRelease` | `ScenarioRepository.PrepareRelease` |
| `ReleaseScripts.Specifications.Scenarios.ScenarioRepository.RunDevScriptsCommandThatMustSucceed` | `ReleaseScripts.Specifications.Scenarios.ScenarioRepository.RunRequiredDevScriptsCommand` |
| `ScenarioRepository.ReleaseTheVersion` | `ScenarioRepository.ReleaseCurrentVersion` |
| `ScenarioRepository.MainGainsACommitThisCheckoutLacks` | `ScenarioRepository.AdvanceMainBeyondCheckout` |
| `ReleaseRepository.AddPackageWithAVersionOfItsOwn` | `ReleaseRepository.AddIndependentlyVersionedPackage` |
| `ScenarioPackage.IsAHeading` | `ScenarioPackage.IsHeading` |
| `Scenarios.CiRunsFirstJobs` | `Scenarios.CiCoverageJobResults` |

## File-based programs

**Test sproj selection** reports candidate sprojs and selection reasons. **Executed tests** come from TRX files.
The **passed test assembly record** stores input hashes. Its path, mutex prefix, JSON keys, MSBuild properties
and the JSON and TSV fields read by other scripts retain their spellings. Types here have no namespace.

| Before | After |
|---|---|
| `CompiledAssembly.BaseTypeInThisAssembly` | `CompiledAssembly.FindLocalBaseType` |
| `SignatureAsText.Of` | `SignatureAsText.Format` |
| `ParameterlessConstructors.In` | `ParameterlessConstructors.GetPublicAndProtectedConstructors` |
| `ExtensionBlocks.ReceiversOfTheMarkers` | `ExtensionBlocks.GetReceiversByMarker` |
| `PublicSurface.Of` | `PublicSurface.Read` |
| `UsageReport.HoldsAnApprovedException` | `UsageReport.HasApprovedException` |
| `UsageReport.DeclaresTheType` | `UsageReport.IsTypeDeclarationFile` |
| `TestAssembly.TestsReadOutsideTheOutputFolder` | `TestAssembly.HasInputsOutsideOutputFolders` |
| `TestAssembly.OtherOutputFoldersItsTestsRead` | `TestAssembly.GetAdditionalInputFolders` |
| `TestAssemblyInputs.Of` | `TestAssemblyInputs.Collect` |
| `TestAssemblyInputs.FilesTheTestsLoad` | `TestAssemblyInputs.GetTestInputFiles` |
| `TestAssemblyInputs.IsTheDocumentationOfTheAssemblyBesideIt` | `TestAssemblyInputs.IsAssemblyDocumentationFile` |
| `TestAssemblyInputs.IsAnAssembly` | `TestAssemblyInputs.IsAssembly` |
| `TestAssemblyInputs.ZeroWhatItsPdbPutsIn` | `TestAssemblyInputs.ClearBuildIdentifiersAndDebugData` |
| `TestAssembliesThatPassedRecord` | `PassedTestAssemblyRecord` |
| `TestAssembliesThatPassedRecordFile` | `PassedTestAssemblyRecordFile` |
| `TestsThatRan.In` | `ExecutedTests.FromTrxFolder` |
| `TestsThatRan.WithNamesItDoesNotRead` | `ExecutedTests.FindMissingTestNames` |
| `TestProjectsAFilterCanMatch.Of` | `TestProjectSelection.FromFilter` |
| `SolutionProject.TheSolutionBuilds` | `SolutionProject.IsBuildEnabledForProject` |
| `SolutionProject.ThatRuns` | `SolutionProject.CreateSelectedProject` |
| `SolutionProject.WhyItRuns` | `SolutionProject.GetSelectionReason` |
| `SolutionProject.SetsItsOwnAssemblyName` | `SolutionProject.HasExplicitAssemblyName` |
| `AssemblyInOutputFolder.TestNamesItCanHold` | `AssemblyInOutputFolder.GetPossibleTestNames` |
| `TestsThatRan` | `ExecutedTests` |
| `TestProjectsAFilterCanMatch` | `TestProjectSelection` |
| `ProjectThatRuns` | `SelectedTestProject` |

## PowerShell functions

The **solution warnings report** uses the latest compilation of each build-enabled sproj.
A **type pair** links a base type with its counterpart at the head revision. The **head type name map**
normalizes declarations before comparison. **CI summaries** report the coverage search and wait.

| Before | After |
|---|---|
| `Add-ProjectBesideItsNeighbour` | `Add-ProjectBesideNeighbor` |
| `Compare-TestAssembliesWithTheirLastPass` | `Compare-TestAssemblyInputsSinceLastPass` |
| `Ensure-ProjectIsInSolution` | `Ensure-SolutionProject` |
| `Get-EveryProjectsWarningsReport` | `Get-SolutionWarningsReport` |
| `Get-LastCompileOfEachProject` | `Get-LatestProjectCompilations` |
| `Get-TestProjectsAFilterCanMatch` | `Get-TestProjectSelection` |
| `Get-FailuresWithNoFailedTestDescription` | `Get-TestAssemblyFailureSummary` |
| `Show-FilesTestProcessesLeftBehind` | `Show-ResidualTestProcessFiles` |
| `Update-TestAssembliesThatPassedRecord` | `Update-PassedTestAssemblyRecord` |
| `Get-ProjectFilesTheSolutionBuilds` | `Get-BuildEnabledProjectFiles` |
| `Format-AsMSBuildWritesAWarning` | `Format-MSBuildWarning` |
| `Test-CompiledByTheBuild` | `Test-CurrentBuildCompilation` |
| `Read-WarningsTheBuildReported` | `Read-BuildWarnings` |
| `Copy-ReferencesToTheProjectItIsMergedInto` | `Copy-ReferencesToMergeTarget` |
| `Add-ToAnUnconditionalItemGroupHolding` | `Add-UnconditionalProjectItem` |
| `GetSolutionStructureViolations` | `Get-SolutionStructureViolations` |
| `GetProjectFilesNamedBySolutionsThatDoNotExist` | `Get-MissingSolutionProjectFiles` |
| `GetProjectFilesOutsideTheFlatLayout` | `Get-ProjectFilesOutsideFlatLayout` |
| `Get-LastReleaseTagBefore` | `Find-PreviousReleaseTag` |
| `Find-NeighbourProject` | `Find-NeighborProject` |
| `Add-ProjectAfterNeighbourInSolution` | `Add-ProjectAfterSolutionNeighbor` |
| `ChangedPaths` | `Get-ChangedPaths` |
| `ChangedProjects` | `Get-ChangedProjects` |
| `FileRenames` | `Get-FileRenames` |
| `ProjectRenames` | `Get-ProjectRenames` |
| `SourceAt` | `Get-RevisionSource` |
| `SourceAtHead` | `Get-HeadSource` |
| `ProjectsAtHead` | `Get-HeadProjects` |
| `IsPublishedPackage` | `Test-PublishedPackage` |
| `MatchingProjects` | `Select-MatchingProjects` |
| `ProjectsToCompareWithTheMergeBase` | `Get-MergeBaseComparisonProjects` |
| `ProjectsToCompareWithTheirRelease` | `Get-ReleaseComparisonProjects` |
| `LastReleaseTagOf` | `Find-ProjectReleaseTag` |
| `CheckOut` | `New-ComparisonWorktree` |
| `Remove-CheckOut` | `Remove-ComparisonWorktree` |
| `PublicApiOf` | `Get-RevisionPublicApi` |
| `BuildProjectsTogether` | `Build-SelectedProjects` |
| `BuiltAssembly` | `Get-BuiltAssemblyPath` |
| `DocfxMetadata` | `New-DocfxMetadata` |
| `ItemsInFolder` | `Read-DocfxMetadataFolder` |
| `NewItem` | `New-ApiItem` |
| `AddMembersFromAssemblies` | `Add-AssemblyMembers` |
| `ItemsOf` | `Read-DocfxMetadataFile` |
| `IsContinuation` | `Test-YamlContinuation` |
| `Unquote` | `Remove-YamlQuotes` |
| `IsType` | `Test-ApiType` |
| `TypesOf` | `Get-ApiTypes` |
| `MembersByType` | `Group-ApiMembersByType` |
| `MembersOf` | `Get-TypeMembers` |
| `NameInNamespace` | `Get-NamespaceRelativeTypeName` |
| `OwnName` | `Get-TypeNameWithArity` |
| `SimpleName` | `Get-SimpleTypeName` |
| `TypePair` | `New-TypePair` |
| `PairedTypes` | `Find-TypePairs` |
| `AddUnambiguous` | `Add-UnambiguousTypePairs` |
| `Unambiguous` | `Select-UnambiguousTypePairs` |
| `ProposalsByFile` | `Get-FileBasedTypePairProposals` |
| `AddFilePair` | `Add-FilePair` |
| `ProposalsByNamespace` | `Get-NamespaceBasedTypePairProposals` |
| `AddMove` | `Add-NamespaceMove` |
| `RenamedSegment` | `Find-RenamedNamespaceSegment` |
| `NamesOnTheHeadSide` | `Get-HeadTypeNameMap` |
| `Alternation` | `Get-NameAlternationPattern` |
| `WithNamesOnTheHeadSide` | `ConvertTo-HeadTypeNames` |
| `WithItsBaseTypesInOrder` | `Sort-DeclarationBaseTypes` |
| `SplitAtTopLevelCommas` | `Split-TopLevelTypeList` |
| `MemberKey` | `Get-MemberKey` |
| `KeyOnTheHeadSide` | `Get-HeadMemberKey` |
| `MemberChange` | `New-MemberChange` |
| `TypeChanges` | `Get-TypeChanges` |
| `Differs` | `Test-DeclarationChange` |
| `Comparison` | `Compare-ApiRevisions` |
| `TypeChangeLines` | `Format-TypeChanges` |
| `Report` | `Format-PublicApiComparison` |
| `SelectProjectsByName` | `Select-ProjectsByName` |
| `BuiltAssemblyOf` | `Get-BuiltAssemblyPath` |
| `EarlierPathsOfTheMovingFiles` | `Get-PreviousExportPaths` |
| `IsUnder` | `Test-PathInFolders` |
| `ProjectFolderOf` | `Get-ProjectFolder` |
| `Invoke-GitIn` | `Invoke-RepositoryGit` |
| `DescribeDuration` | `Format-Duration` |
| `Tell` | `Write-CiSummary` |
| `Fail` | `Stop-CiWait` |
| `MatrixOf` | `Get-OperatingSystemMatrix` |
| `HasPassed` | `Test-CiRunPassed` |
| `FindEarlierRunThatCoversTheCommit` | `Find-EarlierCoveringRun` |
| `Describe` | `Format-CoveringRun` |
| `Show-HowLongEachDatabaseOfTheServiceTookToCreate` | `Show-DbPoolDatabaseCreationTimes` |

## Release checks and reads

A **rejection** stops preparation or simulation. A **read attempt** can time out before the server
responds. A **retry** follows a delay, which the warning reports. The HTTP scenarios check the
response body, retry delays and final timeout.

### Release specification renames

| Before | After |
|---|---|
| `HttpReadRun.OfAServerThatAnswersLate` | `HttpReadRun.RunWithDelayedResponses` |
| `LateAnsweringServer.ThatAnswersLate` | `DelayedResponseServer.Start` |
| `When_a_read_gets_no_answer_within_its_timeout.and_the_second_read_is_answered_in_time` | `When_a_read_gets_no_response_within_its_timeout.and_the_second_read_gets_a_response_in_time` |
| `and_the_second_read_is_answered_in_time.it_returns_the_answer_to_the_second_read` | `and_the_second_read_gets_a_response_in_time.it_returns_the_response_to_the_second_read` |
| `and_the_second_read_is_answered_in_time.it_warns_once_that_the_read_of_the_url_timed_out_and_tries_again_in_5_s` | `and_the_second_read_gets_a_response_in_time.it_warns_once_that_the_read_of_the_url_timed_out_and_retries_in_5_s` |
| `When_a_read_gets_no_answer_within_its_timeout.and_every_read_is_answered_late` | `When_a_read_gets_no_response_within_its_timeout.and_every_response_is_late` |
| `and_every_read_is_answered_late.its_warnings_say_it_tries_again_in_5_10_15_and_15_s_as_after_a_server_error` | `and_every_response_is_late.its_warnings_say_it_retries_in_5_10_15_and_15_s_as_after_a_server_error` |
| `and_every_read_is_answered_late.WhatItDoesNext` | `and_every_response_is_late.GetRetryMessage` |
| `HttpReads.LateAnsweringServer` | `HttpReads.DelayedResponseServer` |
| `HttpReads.When_a_read_gets_no_answer_within_its_timeout` | `HttpReads.When_a_read_gets_no_response_within_its_timeout` |
| `ReadsTryAgainOnServerErrorsPolicy.No_script_reads_GitHub_or_the_web_without_trying_again` | `ReadRetryOnServerErrorPolicy.No_script_reads_GitHub_or_the_web_without_retries` |
| `ReadsTryAgainOnServerErrorsPolicy.It_finds_each_read_that_does_not_try_again_and_lets_writes_and_waits_pass` | `ReadRetryOnServerErrorPolicy.It_finds_each_read_without_retries_and_lets_writes_and_waits_pass` |
| `ReadsTryAgainOnServerErrorsPolicy.ReadsThatDoNotTryAgainUnder` | `ReadRetryOnServerErrorPolicy.FindReadsWithoutRetries` |
| `CodePolicies.ReadsTryAgainOnServerErrorsPolicy` | `CodePolicies.ReadRetryOnServerErrorPolicy` |
| `When_a_changelog_gained_an_entry_since_the_release.and_a_patch_is_asked_for` | `When_a_changelog_gained_an_entry_since_the_release.and_a_patch_is_requested` |
| `and_a_changelog_has_no_section_for_it.the_checks_exit_with_1_refusing_the_release` | `and_a_changelog_has_no_section_for_it.the_checks_exit_with_1_rejecting_the_release` |
| `and_a_changelog_has_no_section_for_it.the_refusal_names_the_version_and_the_changelog_that_lacks_its_section` | `and_a_changelog_has_no_section_for_it.the_rejection_names_the_version_and_the_changelog_that_lacks_its_section` |
| `and_a_package_is_at_a_version_of_its_own.the_checks_exit_with_1_refusing_the_release` | `and_a_package_is_at_a_version_of_its_own.the_checks_exit_with_1_rejecting_the_release` |
| `and_a_package_is_at_a_version_of_its_own.the_refusal_names_the_package_its_version_and_Compzes` | `and_a_package_is_at_a_version_of_its_own.the_rejection_names_the_package_its_version_and_Compzes` |
| `and_the_version_given_is_one_a_release_published.it_refuses_naming_the_release_it_must_be_higher_than` | `and_the_version_given_is_one_a_release_published.it_rejects_the_version_and_identifies_the_release_it_must_exceed` |
| `and_main_has_a_commit_this_checkout_lacks.it_refuses_saying_to_merge_main` | `and_main_has_a_commit_this_checkout_lacks.it_rejects_the_release_and_requests_a_merge_of_main` |
| `and_a_released_section_gained_an_entry.it_refuses_naming_the_section_and_the_entry_its_release_did_not_publish` | `and_a_released_section_gained_an_entry.it_rejects_the_change_and_identifies_the_section_and_unpublished_entry` |
| `When_no_changelog_gained_an_entry_since_the_release.it_refuses_saying_that_a_release_says_what_it_changes` | `When_no_changelog_gained_an_entry_since_the_release.it_rejects_the_release_and_explains_why_changelog_entries_are_required` |
| `and_an_entry_is_added_after_the_preparation.it_refuses_naming_the_entry_and_saying_to_prepare_again` | `and_an_entry_is_added_after_the_preparation.it_rejects_the_release_and_identifies_the_entry_requiring_another_preparation` |
| `and_a_released_section_gained_an_entry.it_refuses_naming_the_section_and_the_entry_its_release_did_not_publish` | `and_a_released_section_gained_an_entry.it_rejects_the_change_and_identifies_the_section_and_unpublished_entry` |

| Before | After |
|---|---|
| `NameOfTheFunctionAround` | `Get-EnclosingFunctionName` |
| `WordsOf` | `Get-CommandArguments` |
| `IsAWriteOrAWait` | `Test-WriteOrWait` |
| `IsAWebWrite` | `Test-WebWrite` |
| `ReadsGitHubWithoutTryingAgain` | `Read-GitHubWithoutRetries` |
| `ReadsTheWebWithoutTryingAgain` | `Read-WebWithoutRetries` |
| `WritesAndWaits` | `Invoke-WritesAndWaits` |
| `ManifestOf` | `New-PackageManifest` |
| `WriteNupkg` | `Write-ScenarioPackage` |

Only the scenarios invoke Find-ReadsWithoutRetries.ps1 and Invoke-StagedReleaseChecks.ps1,
previously Find-ReadsThatDoNotTryAgain.ps1 and Invoke-ReleaseChecksAsCreateReleasesDoes.ps1.
The scanner reads the calls in ReadsWritesAndWaits.ps1 as source text.

### Release preparation and packing

The **release tag** identifies the published changelog section for each package version.
A **package version mismatch** rejects the release. MSBuild receives **node count and priority arguments**.
ReleaseChangelogChecks.ps1 groups two private checks, as Assert-ChangelogsAgreeWithTheReleases.ps1 did.

| Before | After |
|---|---|
| `Get-ArgumentsThatKeepABuildToItsShareOfTheMachine` | `Get-MSBuildNodeCountAndPriorityArguments` |
| `Assert-ReleasedChangelogSectionsAreAsReleased` | `Assert-UnchangedReleasedChangelogSections` |
| `Assert-NoChangelogEntryAwaitsPreparation` | `Assert-NoPendingChangelogEntries` |
| `FormatChangedSection` | `Format-ChangelogSectionChanges` |
| `ReadCompzeVersion` | `Read-CompzeVersion` |
| `GetCompzePackages` | `Get-CompzePackages` |
| `GetPublishedVersionOfProject` | `Get-PublishedPackageVersion` |
| `GetPackagesNotAtCompzesVersion` | `Get-PackageVersionMismatches` |
| `GetPublishablePackages` | `Get-PublishablePackages` |
| `GetPackagesToRelease` | `Get-ReleasePackages` |
| `PackagesWithNoMatchingReleaseTag` | `Select-UntaggedPackages` |
| `GetAllReleaseDetails` | `Get-PackageReleaseDetails` |
| `ShowRelease` | `Show-PackageRelease` |
| `CopyAsWrittenNow` | `Copy-FileWithCurrentTimestamp` |
| `ActiveCombinationsIn` | `Read-ActiveCombinations` |
| `PutAsideIfTheTestsCannotReadIt` | `Move-ObsoleteTestConfiguration` |
| `GetReleaseDetails` | `Find-PackageReleaseDetails` |
| `FormatTag` | `Format-ReleaseTag` |
| `TestTagExists` | `Test-ReleaseTag` |
| `ParsePackageNameAndVersionFromNupkgFilename` | `ConvertFrom-NupkgBaseName` |
| `GetPackagesFromNupkgFiles` | `Get-PackedPackages` |
| `FindProjectChangelogPath` | `Find-ProjectChangelogPath` |
| `GetChangelogSections` | `Get-ChangelogSections` |
| `NewChangelogSection` | `New-ChangelogSection` |
| `ExtractChangelogSectionForVersion` | `Get-VersionChangelogSection` |
| `ReadNupkgManifest` | `Read-NupkgManifest` |
| `WriteReleaseNotesIntoNupkg` | `Set-NupkgReleaseNotes` |
| `SetReleaseNotesElement` | `Set-ReleaseNotesElement` |
| `GetManifestEntry` | `Get-NuspecEntry` |
| `ReleasedEntriesAtItsOwnTag` | `Get-ChangelogEntriesAtVersionTag` |

### CI verification

Two commits are **CI-equivalent** when their differences do not affect CI inputs. A **matrix mismatch**
lists missing or unexpected test jobs. The **verification failure** explains why a run does not qualify.

| Before | After |
|---|---|
| `IsTestedByCi` | `Test-CiInput` |
| `FilesThatDifferBetween` | `Get-ChangedFiles` |
| `AreTheSameToCi` | `Test-CiEquivalence` |
| `GetCommitsTheSameToCiAs` | `Get-CiEquivalentCommits` |
| `GetCiRunsOf` | `Get-CommitCiRuns` |
| `GetCiRun` | `Get-CiRun` |
| `CiRunFromLine` | `ConvertFrom-CiRunTsv` |
| `GetJobsOf` | `Get-CiRunJobs` |
| `IsTestJob` | `Test-CiTestJob` |
| `IsStillRunning` | `Test-PendingCiRun` |
| `WasStartedAsAPartialRun` | `Test-PartialCiRun` |
| `WhyTheTestJobsAreNotTheFullMatrix` | `Find-CiMatrixMismatch` |
| `WhyTheRunHasNotPassed` | `Find-CiVerificationFailure` |
| `GetCiVerification` | `Get-CiVerification` |
| `StartFullCi` | `Start-FullCiRun` |
| `WaitForDispatchedCiRun` | `Wait-DispatchedCiRunCommit` |
| `WaitForCiRunToComplete` | `Wait-CiRunCompletion` |
| `ReportTheWarningsCiBuildsReported` | `Write-CiBuildWarnings` |
| `WithoutTheCheckoutsPath` | `Remove-CheckoutPath` |

### CI matrix selection in a separate merge

Only Select-CiTestJobs.ps1 uses the **pair coverage** check and **job selection** functions below.
The four release entry points reach seven functions of CiTestJobs.ps1, all through
Assert-CiPassedForCommit.ps1 and CiCoverage.ps1. These retain their original spellings and implementations.

- `GetTheFullCiMatrix`
- `GetTheNamesOfTheFullCiMatrix`
- `NameOfCiTestJob`
- `NewCiCombination`
- `NewCiScriptSpecificationsJob`
- `NewCiTestJob`
- `TextOfCiCombination`

The matrix selection changes are confined to CiTestJobs.ps1 and Select-CiTestJobs.ps1.

| Before | After |
|---|---|
| `TheJobsThatTestCombinations` | `Select-CiCombinationJobs` |
| `AssertEveryPairIsTested` | `Assert-CiPairCoverage` |
| `TestProjectsOfCiTestJob` | `Get-CiTestProjectSelection` |
| `BuildOfCiTestJob` | `Get-CiBuildScope` |
| `DumpsArtifactLabelOfCiTestJob` | `Get-CiDumpArtifactLabel` |
| `ParseCiChoice` | `ConvertFrom-CiChoice` |
| `SelectCiTestJobs` | `Select-CiMatrixJobs` |
| `ValuesOf` | `Get-MatrixValues` |
| `IsChosen` | `Test-SelectedJob` |
