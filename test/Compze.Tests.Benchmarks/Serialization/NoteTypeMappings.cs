using Compze.Tests.Benchmarks.MemoryImageStateStore;
using Compze.Tests.Benchmarks.Serialization;
using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(NoteTypeMappings))]

namespace Compze.Tests.Benchmarks.Serialization;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class NoteTypeMappings : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map
      .Map<INoteTevent>("3f0f8f3e-1c2a-4c55-9a51-6d1b8a0e2c11")
      .Map<INoteTevent.ICreated>("5b7d0c2a-8e4f-4a1b-b6c3-2d9e7f1a0b22")
      .Map<NoteTevent>("7c9e1f4b-2a3d-4e5f-8a6b-1c2d3e4f5a33")
      .Map<NoteTevent.Created>("9d1f3a5c-4b6e-4f7a-9b8c-2d3e4f5a6b44")
      .MapOpenGeneric(typeof(NoteTevent<>), "a2b4c6d8-5e7f-4a1b-8c9d-3e4f5a6b7c55")
      .Map<IMatchCondition>("b3c5d7e9-6f8a-4b2c-9d0e-4f5a6b7c8d66")
      .Map<ContainsWord>("c4d6e8fa-7a9b-4c3d-8e1f-5a6b7c8d9e77")
      .Map<StartsWith>("d5e7f9ab-8bac-4d4e-9f2a-6b7c8d9eaf88")
      .Map<KeptInPrivateMembers.ContainsWord>("60874902-5a92-4387-869c-182b5fd2e9ae")
      .Map<KeptInPrivateMembers.StartsWith>("51773887-df1c-4e3a-abe4-05f8910c087c")
      .Map<Sentence>("6c146024-7895-4fb0-8b47-77fa8fc64edd")
      .Map<KeptInPrivateMembers.Sentence>("7d5e5cca-d271-4910-abf0-c6c58d2da94f")
      .Map<CachedNote>("8a3cd509-c102-420f-8399-5e94a3b34116")
      .Map<ICachedNoteTevent>("3682ee4b-5233-48cb-9f37-115b69877941")
      .Map<ICachedNoteTevent.ICreated>("aa154e81-5d97-4ff7-8425-f2be3ab5df19")
      .Map<ICachedNoteTevent.IAnswerChanged>("43db0a37-342b-422d-9845-c1fe62c5d4fe")
      .Map<CachedNoteTevent>("e7d836b7-0846-4c22-96d0-7711f27c2242")
      .Map<CachedNoteTevent.Created>("3e6558ff-1334-4608-a1b0-c24cba90e7ca")
      .Map<CachedNoteTevent.AnswerChanged>("023fbf17-175c-459d-8c9c-ada400afa275")
      .MapOpenGeneric(typeof(CachedNoteTevent<>), "73ac7d47-a5b2-4cb8-ae7e-c5bf59b3fbb6");
}
