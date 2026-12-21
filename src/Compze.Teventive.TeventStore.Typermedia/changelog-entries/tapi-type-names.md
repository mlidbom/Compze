- **Breaking: `TeventStoreApi`'s tueries and tommand are named for their kind.** Code that names the types renames them.
  Code that only calls the methods that create them, such as `Tueries.GetForUpdate`, compiles unchanged. Stored type ids
  are unchanged.
  - `TeventStoreApi.TueryApi.TaggregateLink` is `GetTaggregateForUpdateTuery`: it gets the taggregate for update.
  - `TeventStoreApi.TueryApi`: `GetTaggregateTuery`, `GetTaggregateHistoryTuery` and
    `GetReadOnlyCopyOfTaggregateVersionTuery`, where each lacked `Tuery`.
  - `TeventStoreApi.TommandApi.CreateTaggregate` is `CreateTaggregateTommand`.
