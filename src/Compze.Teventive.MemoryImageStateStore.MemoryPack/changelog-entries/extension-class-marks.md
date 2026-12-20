- **Breaking change for compiled consumers: `TaggregateFilesBuilderMemoryPackCE` is
  `TaggregateFilesBuilderMemoryPackExtensions`, and `TaggregateRowsBuilderMemoryPackCE` is
  `TaggregateRowsBuilderMemoryPackExtensions`.** Rebuild against this version. Code that calls `UseMemoryPackCache()` as a
  member needs no change.
