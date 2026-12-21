- **`ISerializationSamples.FromFolder` finds the assemblies of the stored classes in the type mappings, and no longer
  takes both.** An assembly missing from the list was overlooked in silence, and the classes stored from it went without
  samples. Now there are two methods:
  - `FromFolder(folder, declareTypes)` requires a value listed of each stored class in every assembly that
    `declareTypes` declares, Compze's own left out. Code that passed both arguments deletes the list of assemblies.
    Pass the method that the migration of your domain database declares its types with, so that no assembly it reads can
    be missing.
  - `FromFolder(folder, storedClassAssemblies)` is for snapshots known by a name of their class's own, with no type
    mappings. Code that passed no type mappings compiles unchanged.
- The check may now fail for a stored class in an assembly that was mapped and not listed. List a value of it, and commit
  the sample the check stores.
