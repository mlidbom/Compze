- **Breaking: the store serializes its snapshots with nothing declared.** Delete `SystemTextJsonTaggregateSnapshotSerializer()`
  from your container's composition: it is gone.
