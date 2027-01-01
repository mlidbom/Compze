- **The cache holds each taggregate's version,** which Compze.Teventive.MemoryImageStateStore now persists. The first start
  after the upgrade reads every file or row once, and writes the cache anew.
