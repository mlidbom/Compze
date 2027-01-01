- **A taggregate's `Version` continues across loads,** where each load used to restore it at version 1. So of two versions of a
  taggregate the higher is the newer, also after a restart, and the `TaggregateVersion` of its tevents no longer repeats. What
  is stored already starts at version 1.
- **Each JSON file holds its taggregate's version,** as its first member: `"$version": 7`. What this means for you:
  - **Earlier versions of Compze can't load a file that holds a version.** To go back to one, first remove the
    `"$version"` line from each file.
  - **A file without a version still loads,** at version 1. It gets the version when its taggregate next changes, or when you
    call `IMemoryImageStateStore.WriteAllToStorage`, which writes every file.
  - **A change that is undone leaves the file changed,** since its version is higher. Version control then still lists it.
  - **The texts that `ITaggregateJsonFiles.GetFileText` returns hold the version too,** and `DeserializeTaggregate` restores the
    version that its text holds.
  - **A snapshot must be serialized as a JSON object with members.** A unit of work that changes a taggregate whose snapshot is
    another kind of value, such as a list or a string, now fails, naming the class. Give the class a snapshot type with members.
- **Each row in the tables holds its taggregate's version,** in a new column `Version`, which the store adds to an existing table
  when it first uses the database. You need to do nothing. SQL of your own that inserts a row without a version gets
  version 1.
- **`IMemoryImageStateStore.LoadFromStorage` loads each version as it is stored,** also when it is lower than the one in memory, as
  after another program set the files back to an older state. `StorageChanges.Changed` includes a taggregate whose version
  alone differs.
