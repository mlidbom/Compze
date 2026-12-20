using Compze.Abstractions;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

[assembly: SerializedDataVersion(TheBuilds.Version1)]
[assembly: AssemblyTypeMapper(typeof(TheBuilds.TypeIds))]

namespace Compze.SerializedDataMigrations.Specifications.TheStoredTypes;

///<summary>The two builds of the application whose stored data the specifications migrate: the build of version 1 of this assembly's<br/>
/// serialized data, which this assembly declares, and the build of version 0, before a <see cref="Receipt"/>'s members were renamed. Each<br/>
/// build has a type map of its own, which maps its types to the same TypeIds: the types the build of version 0 had, such as<br/>
/// <see cref="ReceiptAsOfVersion0"/>, are those of version 1 as they were then.</summary>
static class TheBuilds
{
   internal const int Version1 = 1;

   ///<summary>The type map of the build of <paramref name="version"/>, 0 or 1, with the mappings of Compze's assemblies that its stores and<br/>
   /// endpoints require: a container is given it in place of the one it would compose. Without the mappings of <paramref name="leftUnmapped"/>,<br/>
   /// as a build that no longer has those types.</summary>
   internal static ITypeMap TypeMapOf(int version, params Type[] leftUnmapped)
   {
      //hack: TypeMapBuilder maps an assembly's types only through the assembly's one IAssemblyTypeMapper, so the type maps of the two builds
      //   come from one mapper, which maps the types of the build whose type map this flow builds: a value of this flow alone, which no other
      //   thread sees. Don't copy it: an application's builds are separate assemblies.
      TypeIds.TheBuildBeingMapped.Value = new BuildBeingMapped(version, leftUnmapped);
      try
      {
         return new TypeMapBuilder().MapTypesFromAssemblyContaining<EntityId>()
                                    .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
                                    .MapTypesFromAssemblyContaining<ExactlyOnceEndpoint>()
                                    .MapTypesFromAssemblyContaining<ITaggregateTevent>()
                                    .MapTypesFromAssembly(typeof(TheBuilds).Assembly)
                                    .Build();
      }
      finally
      {
         TypeIds.TheBuildBeingMapped.Value = null;
      }
   }

   ///<summary>This assembly's name, as a domain database records its version.</summary>
   internal static string AssemblyName => typeof(TheBuilds).Assembly.GetName().Name!;

   ///<summary>The TypeIds of this assembly's types, as the build whose type map is built maps them: see <see cref="TypeMapOf"/>.</summary>
#pragma warning disable CA1812 // Instantiated through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
   internal sealed class TypeIds : IAssemblyTypeMapper
#pragma warning restore CA1812
   {
      ///<summary>The build whose type map this flow builds: see <see cref="TypeMapOf"/>. Null outside it, as for the build of version 1.</summary>
      internal static readonly AsyncLocal<BuildBeingMapped?> TheBuildBeingMapped = new();

      public void Map(IAssemblyTypeMappingRegistrar map)
      {
         var build = TheBuildBeingMapped.Value ?? new BuildBeingMapped(Version1, []);
         map.Map<ReceiptBookTevent.Created>("4c51c9f0-8f43-4c73-9f0b-2c3e7d2a9a01")
            .Map<ReceiptBookTevent.ReceiptAdded>("1f8e6b2d-5a77-4a0e-8c5e-6b2f3c9d8e02")
            .MapOpenGeneric(typeof(ReceiptBookTevent<>), "9a2d4e6f-1b3c-4d5e-8f70-a1b2c3d4e503")
            .Map<IReceiptTevent>("e3b1c2d4-5f60-4718-9a2b-3c4d5e6f7a04");
         if(build.Version == 0)
         {
            MapUnlessLeftUnmapped<ReceiptBookAsOfVersion0>("c0a8e7d6-4b3a-4f29-8e1d-0c9b8a7f6e05");
            MapUnlessLeftUnmapped<FileReceiptAsOfVersion0>("7b6a5948-3726-4154-8e3f-2a1b0c9d8e06");
            MapUnlessLeftUnmapped<ReceiptFiledAsOfVersion0>("2d3c4b5a-6978-4f6e-9d0c-1b2a3f4e5d07");
         }
         else
         {
            MapUnlessLeftUnmapped<ReceiptBook>("c0a8e7d6-4b3a-4f29-8e1d-0c9b8a7f6e05");
            MapUnlessLeftUnmapped<FileReceipt>("7b6a5948-3726-4154-8e3f-2a1b0c9d8e06");
            MapUnlessLeftUnmapped<ReceiptFiled>("2d3c4b5a-6978-4f6e-9d0c-1b2a3f4e5d07");
         }

         void MapUnlessLeftUnmapped<TType>(string typeId)
         {
            if(!build.LeftUnmapped.Contains(typeof(TType))) map.Map<TType>(typeId);
         }
      }
   }

   ///<summary>The build whose type map is built: its version, and the types its map leaves unmapped.</summary>
   internal sealed class BuildBeingMapped(int version, IReadOnlyCollection<Type> leftUnmapped)
   {
      internal int Version { get; } = version;
      internal IReadOnlyCollection<Type> LeftUnmapped { get; } = leftUnmapped;
   }
}
