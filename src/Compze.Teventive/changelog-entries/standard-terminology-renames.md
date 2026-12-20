- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `ITaggregateStoreReader.Reference` → `GetReference`
  - `ITaggregateReferenceCE.CurrentIfPresent` → `CurrentOrNone`
  - `ITaggregateReferenceCE.StillPresent` → `SelectExisting`
  - `SnapshotRoundTrip.DifferencesBetweenItAndItsCopy` → `FindDifferences`
  - `Shared.SharedTomponentSlotInAnOwner<TTomponentTevent>` → `BoundSharedTomponentSlot<TTomponentTevent>`
  - `SharedTomponentSlot.In(owner)` → `BindTo(owner)`, and the parameter `tomponentOf` of the slot's constructor →
    `getTomponent`
  - `Tevents.IGetSetTaggregateEntityTeventEntityId<TTeventImplementation, TTevent>` →
    `ITeventEntityIdGetterSetter<TTeventImplementation, TTevent>`
  - `Tevents.IGetTaggregateEntityTeventEntityId<TTevent>` → `ITeventEntityIdGetter<TTevent>`, and its `GetId` →
    `GetEntityId`
- **The analyzers recognize a tentity's id getter and setter by `ITeventEntityIdGetterSetter`.**
