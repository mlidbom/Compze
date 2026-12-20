# What sharing the System.Text.Json serializer's options across containers would save

Measured 2026-12-08 for topic 80da3fb7aa8b443ea4a29b7959739702, on the branch stj-options-shared-across-containers. The
prototype was commit a527032d: a switch, `CompzesJsonSerializerOptions.SharedAcrossContainers`, and counters of the
options and contracts each process builds.

## Why it costs anything

Each of the five serializers a container registers builds its own `JsonSerializerOptions` with
`CompzesJsonSerializerOptions.For(typeMap[, rules])`. System.Text.Json builds a type's contract once per options instance,
running Compze's modifiers on it, and `DomainTypesAsTheyAre` compiles an expression for each private setter and non-public
constructor. So every container builds every contract it uses again. System.Text.Json's own emitted accessors are cached
process-wide for a second (`ReflectionEmitCachingMemberAccessor`, 1 s sliding), so in a busy run most of them aren't
emitted again.

Four of the five serializers build identical options: only the tevent store's adds a rule.

## The benchmark

`SerializerOptionsSharedAcrossContainersBenchmarks` of commit a527032d, now `ContainerStartAndFirstSerializationsBenchmarks`
without the comparison, on threadripper with the machine to itself, BenchmarkDotNet in-process.
A container with all five serializers resolved, and in the second case one note written and read through the snapshot
serializer (both shapes), the document serializer and the Typermedia serializer. Processor time is the whole process's,
per container: the garbage collector and the JIT included.

| Case | Thread time | Processor time | Contracts built | Methods compiled | JIT time | Allocated |
| --- | --- | --- | --- | --- | --- | --- |
| Start, options of their own | 418 µs | 594 µs | 0 (5 options) | 0.2 | 74 µs | 192 KB |
| Start, shared | 130 µs | 134 µs | 0 | 0 | 1 µs | 123 KB |
| Start and first serializations, options of their own | 7,293 µs | 9,128 µs | 83 | 23.7 | 3,978 µs | 1,008 KB |
| Start and first serializations, shared | 331 µs | 333 µs | 0 | 0 | 0 | 191 KB |

So on threadripper, about 0.1 ms of processor time per contract and per options instance. A run on the workstation,
not isolated, gave about half that: 3,978 µs against 109 µs per container.

## Compze's suite

`dotnet test Compze.AllProjects.slnx`, Debug, the default combinations (MySql:Microsoft over named pipes and TCP), on
threadripper under `C-Measure-Command`, with the counters on:

- **Built:** 7,638 options and 32,634 contracts in all. Compze.Tests.Integration 3,858 and 17,840; Compze.Tessaging.Specifications
  2,916 and 8,578; the rest under 4,000 contracts each.
- **The run:** 2,322 processor-seconds in its test processes, 190 s wall.
- **What sharing would save:** about 32,634 × 0.1 ms + 7,638 × 0.1 ms ≈ 4 s of processor time, about 0.2% of the run. Twice
  the benchmark's cost per contract, as when System.Text.Json's accessor cache misses more often in a sparser run, would
  still be under 0.5%.

## Cloyt's suite

Not counted: it uses Compze through packages. Its trace put about 78,000 dynamic methods per run in Compze's serializer.
At the benchmark's JIT time per compiled method on the workstation, about 0.08 ms, that is about 6 s of JIT alone, perhaps
6–15 s of processor time with the contracts around them, and about 2 s of the finalizer thread's. Its run's total
processor time wasn't measured. At around 1,000 processor-seconds it would be about 1%.

## Holes in a cross-container key

Checked by reading the code; neither is a hole if the key is the type map's whole content:

- **The type map can't change** once built: `TypeMapBuilder.Build()` copies its declarations into an immutable `TypeMap`,
  and only Compze's own `TypeMap` reaches the serializer (`TypesTheTypeMapLists` asserts the internal listing interface).
- **The options reach no container state,** but the `$type` converters call the type map as they serialize, so a shared
  options instance uses the first container's map. The key must cover all inputs to the map's lookups.
- **Lifetime:** a process-wide cache holds references to every type it serialized, so each remains loaded for the life of the process.

## Built, 2026-12-09

Cloyt's specifications measured System.Text.Json at 20% of the processor time of its UI's specifications, three quarters of it
preparing each new container's options (topic 80da3fb7aa8b443ea4a29b7959739702, entry 14), so the cross-container sharing
was built after all, on the design the holes above were checked for:

- `TypeMapBuilder.Build()` gives one map for equal content: `TypeMapContent` holds all inputs to a `TypeMap`'s lookups,
  and its equality takes in every field, found by reflection, so a field added later can't be left out of the key.
- `CompzesJsonSerializerOptions` caches the options built for each map instance and sequence of a serializer's rules.
- Both hold weakly: the maps by weak reference, the options in a `ConditionalWeakTable` keyed by the map.

`ContainerStartAndFirstSerializationsBenchmarks` on this workstation, before (main at 2030a4516) and after, each run at
55–59% mean processor load from other work:

| Case | Processor time before | after | Allocated before | after |
| --- | --- | --- | --- | --- |
| Start | 137 µs | 61 µs | 165 KB | 110 KB |
| Start and first serializations | 1,794 µs | 124 µs | 595 KB | 179 KB |

BenchmarkDotNet collects the garbage before each iteration, when no container holds the map, so each iteration's first
container builds the map and its options again; the means include that.
