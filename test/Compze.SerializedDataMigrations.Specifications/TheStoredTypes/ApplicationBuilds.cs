using Compze.Abstractions;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

[assembly: SerializedDataVersion(ApplicationBuilds.Version1)]
[assembly: AssemblyTypeMapper(typeof(ApplicationBuilds.TypeIds))]

namespace Compze.SerializedDataMigrations.Specifications.TheStoredTypes;

///<summary>The two builds of the application whose stored data the specifications migrate: the build of version 1 of this assembly's<br/>
/// serialized data, which this assembly declares, and the build of version 0, before a <see cref="Receipt"/>'s members were renamed. Each<br/>
/// build has a type map of its own, which maps its types to the same TypeIds: the types the build of version 0 had, such as<br/>
/// <see cref="ReceiptAsOfVersion0"/>, are those of version 1 as they were then.</summary>
static class ApplicationBuilds
{
   internal const int Version1 = 1;

   ///<summary>The type map of the build of <paramref name="version"/>, 0 or 1, with the mappings of Compze's assemblies that its stores and<br/>
   /// endpoints require: a container is given it in place of the one it would compose. Without the mappings of <paramref name="excludedTypes"/>,<br/>
   /// as a build that no longer has those types.</summary>
   internal static ITypeMap CreateTypeMap(int version, params Type[] excludedTypes)
   {
      //hack: TypeMapBuilder maps an assembly's types only through the assembly's one IAssemblyTypeMapper, so the type maps of the two builds
      //   come from one mapper, which maps the types of the build whose type map this flow builds: a value of this flow alone, which no other
      //   thread sees. Don't copy it: an application's builds are separate assemblies.
      TypeIds.CurrentBuild.Value = new BuildMappingContext(version, excludedTypes);
      try
      {
         return new TypeMapBuilder().MapTypesFromAssemblyContaining<EntityId>()
                                    .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
                                    .MapTypesFromAssemblyContaining<ExactlyOnceEndpoint>()
                                    .MapTypesFromAssemblyContaining<ITaggregateTevent>()
                                    .MapTypesFromAssembly(typeof(ApplicationBuilds).Assembly)
                                    .Build();
      }
      finally
      {
         TypeIds.CurrentBuild.Value = null;
      }
   }

   ///<summary>This assembly's name, as a domain database records its version.</summary>
   internal static string AssemblyName => typeof(ApplicationBuilds).Assembly.GetName().Name!;

   ///<summary>The TypeIds of this assembly's types, as the build whose type map is built maps them: see <see cref="ApplicationBuilds.CreateTypeMap"/>.</summary>
#pragma warning disable CA1812 // Instantiated through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
   internal sealed class TypeIds : IAssemblyTypeMapper
#pragma warning restore CA1812
   {
      ///<summary>The build whose type map this flow builds: see <see cref="ApplicationBuilds.CreateTypeMap"/>. Null outside it, as for the build of version 1.</summary>
      internal static readonly AsyncLocal<BuildMappingContext?> CurrentBuild = new();

      public void Map(IAssemblyTypeMappingRegistrar map)
      {
         var build = CurrentBuild.Value ?? new BuildMappingContext(Version1, []);
         map.Map<ReceiptBookTevent.Created>("4c51c9f0-8f43-4c73-9f0b-2c3e7d2a9a01")
            .Map<ReceiptBookTevent>("8e1f2a3b-4c5d-4e6f-9a0b-1c2d3e4f5a0b")
            .Map<IReceiptBookTevent>("3a4b5c6d-7e8f-4a9b-8c0d-1e2f3a4b5c0c")
            .Map<IReceiptBookTevent.Created>("6f7a8b9c-0d1e-4f2a-9b3c-4d5e6f7a8b0d")
            .Map<IReceiptBookTevent.ReceiptAdded>("9c0d1e2f-3a4b-4c5d-8e6f-7a8b9c0d1e0e")
            .Map<IReceiptBookTevent.ReceiptAddedAsOfVersion0>("b1c2d3e4-f5a6-4b7c-9d8e-0f1a2b3c4d0f")
            .Map<IReceiptBookTevent.ReceiptNoted>("a7b8c9d0-e1f2-4a3b-9c4d-5e6f7a8b9c13")
            .MapOpenGeneric(typeof(ReceiptBookTevent<>), "9a2d4e6f-1b3c-4d5e-8f70-a1b2c3d4e503")
            .Map<IReceiptTevent>("e3b1c2d4-5f60-4718-9a2b-3c4d5e6f7a04");
         if(build.Version == 0)
         {
            MapUnlessExcluded<ReceiptBookAsOfVersion0>("c0a8e7d6-4b3a-4f29-8e1d-0c9b8a7f6e05");
            MapUnlessExcluded<ReceiptBookTevent.ReceiptAddedAsOfVersion0>("1f8e6b2d-5a77-4a0e-8c5e-6b2f3c9d8e02");
            //A tevent store requires every class of a taggregate's tevents mapped: this build doesn't have the class of version 1.
            MapUnlessExcluded<ReceiptBookTevent.ReceiptAdded>("d4e5f6a7-b8c9-4d0e-8f1a-2b3c4d5e6f10");
            MapUnlessExcluded<ReceiptBookTevent.ReceiptNoted>("f6a7b8c9-d0e1-4f2a-8b3c-4d5e6f7a8b12");
            MapUnlessExcluded<ReceiptAsOfVersion0>("5e4d3c2b-1a09-4f87-9e6d-5c4b3a2f1e08");
            MapUnlessExcluded<FileReceiptAsOfVersion0>("7b6a5948-3726-4154-8e3f-2a1b0c9d8e06");
            MapUnlessExcluded<ReceiptFiledAsOfVersion0>("2d3c4b5a-6978-4f6e-9d0c-1b2a3f4e5d07");
         }
         else
         {
            MapUnlessExcluded<ReceiptBook>("c0a8e7d6-4b3a-4f29-8e1d-0c9b8a7f6e05");
            MapUnlessExcluded<ReceiptBookTevent.ReceiptAdded>("1f8e6b2d-5a77-4a0e-8c5e-6b2f3c9d8e02");
            //A tevent store requires every class of a taggregate's tevents mapped: this build doesn't have the classes of version 0.
            MapUnlessExcluded<ReceiptBookTevent.ReceiptAddedAsOfVersion0>("e5f6a7b8-c9d0-4e1f-9a2b-3c4d5e6f7a11");
            MapUnlessExcluded<ReceiptBookTevent.ReceiptNoted>("b8c9d0e1-f2a3-4b4c-8d5e-6f7a8b9c0d14");
            MapUnlessExcluded<Receipt>("5e4d3c2b-1a09-4f87-9e6d-5c4b3a2f1e08");
            MapUnlessExcluded<FileReceipt>("7b6a5948-3726-4154-8e3f-2a1b0c9d8e06");
            MapUnlessExcluded<ReceiptFiled>("2d3c4b5a-6978-4f6e-9d0c-1b2a3f4e5d07");
         }

         void MapUnlessExcluded<TType>(string typeId)
         {
            if(!build.ExcludedTypes.Contains(typeof(TType))) map.Map<TType>(typeId);
         }
      }
   }

   ///<summary>The build whose type map is built: its version, and the types its map leaves unmapped.</summary>
   internal sealed class BuildMappingContext(int version, IReadOnlyCollection<Type> excludedTypes)
   {
      internal int Version { get; } = version;
      internal IReadOnlyCollection<Type> ExcludedTypes { get; } = excludedTypes;
   }
}
