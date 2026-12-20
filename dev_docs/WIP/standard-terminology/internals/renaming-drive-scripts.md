# Development and CI scripts

[renaming-drive-scripts](pow:8241ee0cfcea5b28be9934088beff454) follows the [term sheet](../term-sheet.md).

## Development commands

- **Store** TRX files, input hashes and compiler warnings. **Cache** job logs.
- **Retain** files after a run and MSBuild nodes between builds. **Preserve** formatting and line endings.
- **Distinguish** overloads and failure outcomes. **Report** results. A filter **matches** tests.
- A command **rejects** a request. A lab guest **responds** to requests. A check **retries** on failure.
- The lab uses a **static address**. A client **discovers** an endpoint through the registry.

Command spellings, parameters, generated csproj text, stored records and parsed output stay unchanged.

## CI

- A **coverage search** finds an earlier full CI run covering the commit. A **partial run** cannot verify a commit.
- GitHub returns a **response**. The wait **polls** the run and **retries** failed reads.
- The runner **stores** dumps as artifacts and **preserves** load samples when recording stops.
