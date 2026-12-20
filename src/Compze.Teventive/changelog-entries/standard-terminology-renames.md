- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `IMutableTeventDispatcher<TTevent>.Handles(tevent)` → `CanHandle(tevent)`
  - the parameters `runBeforeHandlers` and `runAfterHandlers` of `ITeventSubscriber<TTevent>.BeforeHandlers` and
    `AfterHandlers` → `action`
  - the parameter `theTevent` of `ITeventiveInternals.PublishInternal` → `tevent`
