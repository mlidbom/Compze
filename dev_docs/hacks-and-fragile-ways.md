# Hacks and fragile ways in Compze

Where Compze's code depends on something that may change without notice, such as an operating system's interface that
its documentation reserves for itself. Each entry's code carries a `hack:` comment naming it, so that one search finds
every place: `grep -rn "hack:" src Directory.Build.targets`.

### `windows-process-ids-using-a-file`: the processes using one file

- **Does:** `NtQueryInformationFile` with `FileProcessIdsUsingFileInformation` (47), which Microsoft's documentation calls
  "reserved for system use", through a handle opened only to read the file's attributes.
  `src/Compze.Internals.SystemCE/IOCE/IdsOfTheProcessesUsingAFile.cs`.
- **Depends on:** the information class's number and its layout: a count, then the process ids, each as long as a
  pointer.
- **Fails:** if Windows changes it, `IdsOfTheProcessesUsingAFile.Of` throws an `IOException` naming the NTSTATUS, and
  `FileReplacement`'s failures say that Windows didn't tell who uses the file, instead of naming the processes.
- **Could replace it:** Windows' Restart Manager, which is documented, at about 700 ms a file instead of about 80 ms,
  and which refuses a folder (measured 2026-11-24).
- **Also used by:** the tooling in `~/.claude`, whose entry of the same name is in its `dev_docs/hacks-and-fragile-ways.md`.

### `msbuild-compile-inputs-hash`: compiling again when the compiler's features change

- **Does:** adds `$(Features)` to the item `CoreCompileCache` before the SDK's target `_GenerateCompileDependencyCache`
  hashes it into `obj/<project>.CoreCompileInputs.cache`, which decides whether an incremental build compiles again.
  `Directory.Build.targets`, target `CompzeCompileAgainWhenTheCompilerFeaturesChange`.
- **Depends on:** the names of that target and that item, both private to the SDK (`Microsoft.Common.CurrentVersion.targets`).
- **Fails:** loudly. `CompzeStopWhenTheCompilerFeaturesAreOutsideTheHash` stops the build before `CoreCompile` when
  `CoreCompileCache` lacks the features or holds none of the compiled files. Without it, a rename would leave each assembly compiled as
  it was after a build with `/p:CompzeRuntimeAsync=false`, or the reverse, silently.
- **Could replace it:** nothing documented, as of the .NET 11 SDK: the SDK hashes the defines and the language version,
  not the features.

### Recognising SqlClient cancellation before the first packet

`SqlExceptions.MsSql.IsCancellationBeforeFlushingTheFirstPacket` recognises the ordinary
`InvalidOperationException` SqlClient 6.1.3 throws from its internal `TdsParserStateObject.ExecuteFlush`.
The exception has no public error code that distinguishes it from a caller's own exception.
`When_SqlClient_is_writing_a_command_that_has_not_been_sent` cancels a real command at that point and
checks the caller receives its cancellation token. A driver upgrade that moves the throw breaks that specification.
