# Changelog

All notable changes to Compze.Serialization.SystemTextJson.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.67.0-alpha

- **The first release: serialization samples, `ISerializationSamples`.** A consumer's specification lists a value of each
  shape its stores keep: taggregate snapshots, tevents, exactly-once tessages and documents. The check keeps the JSON
  Compze's stores write of each in a file, checked in, and reads every such sample back with each later build. It fails
  for a sample that no longer reads, one that loses a stored value when read and written again, and a class the stores
  keep with no value listed. So a stored member renamed without keeping its stored name, or a type id mapping removed,
  fails a specification before it ships.
