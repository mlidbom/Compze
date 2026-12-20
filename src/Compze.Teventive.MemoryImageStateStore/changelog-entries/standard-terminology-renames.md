- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage` → `WaitForStorageRelease`, and its
    parameter `atMost` → `timeout`
  - The parameter `atMost` of `MemoryImageStateStoreBuilder.LoadOnThreads` → `maxThreads`
  - The parameter `folderWith` of `MemoryImageStateStoreBuilder.StoreInJsonFiles<TService>` → `getFolder`
  - The parameter `keysOf` of `MemoryImageStateStoreBuilder.Index` → `getKeys`
  - `TaggregateFilesBuilder.FolderOf` → `UseFolder`
  - `Testing.TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory` → `UseInMemoryFileSystem`, and the parameter `files`
    of its overload → `fileSystem`
  - `ITaggregateJsonFiles.FileTextOf` → `GetFileText`
  - `ITaggregateJsonFiles.TaggregateFromFileText` → `DeserializeTaggregate`
  - `TaggregateOfAFile` → `TaggregateFileIdentity`
  - `ITaggregateTables.RunHoldingTheTablesAsync` → `RunWithTablesLockedAsync`, both overloads, and their parameter
    `waitingAtMost` → `timeout`
  - `ChangesFoundInStorage` → `StorageChanges`
  - The parameter `changeTheStorageFirst` of `IMemoryImageStateStore.LoadFromStorage` → `beforeLoad`
  - `Testing.IFileSystemInMemory` → `Testing.IInMemoryFileSystem`
- **The message that says how to name a class's folder says `UseFolder`.**
