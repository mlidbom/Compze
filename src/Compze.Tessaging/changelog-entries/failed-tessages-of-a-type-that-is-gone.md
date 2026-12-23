- **Fixed: a failed tessage could stop its endpoint once the tessage's type was gone from the code,** deleted or without
  its type mapping. An endpoint that observes `ITessageMarkedFailed` stopped itself right after each start. One that
  doesn't ran, but listing its failed tessages threw, for those of every other type too. Now:
  - Such a tessage is listed, and reported after each start, under the last name its type had:
    `FailedTessageResource.TessageTypeName` and `ITessageMarkedFailed.TessageTypeName`. Observers get it untyped, and
    typed reads such as `EndpointAdministration.FailedTessagesOf<TTessage>()` skip it.
  - Its `FailedTessageResource.Retry` is null, since nothing could handle it. Posting a retry taken while the endpoint had
    the type throws an `InvalidOperationException`, and leaves the tessage marked failed.
  - Once the endpoint has the type again, the tessage can be retried as any other.
  - You no longer need to delete such tessages from the inbox table before you delete their type.
  - An endpoint still refuses to start while its inbox holds a tessage of such a type that it hasn't handled yet. The error
    names the type.
- **`FailedTessageResource.Retry` is also null for a failed tevent whose own type has gone since it was marked failed, while
  its publisher wrapper's type has not.** It had a retry, which could only fail again.
