- **Breaking: `Administration.FailedTessage` is `FailedTessageResource`, and so is `FailedTessage<TTessage>`.** The types of
  a tapi are named for their kind: `...Resource` or `...Page`, `...Tuery` and `...Tommand`. Code that names the type
  renames it. Code that takes it from a page with `var` compiles unchanged.
