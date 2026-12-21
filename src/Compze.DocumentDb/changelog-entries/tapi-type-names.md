- **Breaking: `DocumentDbApi`'s tueries and tommands are named for their kind.** Code that names the types renames them.
  Code that only calls the methods that create them, such as `Tueries.GetForUpdate`, compiles unchanged.
  - `DocumentDbApi.TueryApi`: `GetDocumentForUpdateTuery`, `TryGetDocumentTuery` and `GetReadOnlyCopyOfDocumentTuery`, where
    each lacked `Tuery`.
  - `DocumentDbApi.Tommand`: `SaveDocumentTommand` and `DeleteDocumentTommand`, where each lacked `Tommand`.
