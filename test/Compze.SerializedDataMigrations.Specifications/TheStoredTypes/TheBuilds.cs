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
   /// endpoints require: a container is given it in place of the one it would compose. Without the mapping of the build's receipt book unless<br/>
   /// <paramref name="mappingTheReceiptBook"/>, as a build that no longer has the class.</summary>
   internal static ITypeMap TypeMapOf(int version, bool mappingTheReceiptBook = true)
   {
      lock(TypeIds.Lock)
      {
         TypeIds.OfVersion = version;
         TypeIds.MapsTheReceiptBook = mappingTheReceiptBook;
         return new TypeMapBuilder().MapTypesFromAssemblyContaining<EntityId>()
                                    .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
                                    .MapTypesFromAssemblyContaining<ExactlyOnceEndpoint>()
                                    .MapTypesFromAssemblyContaining<ITaggregateTevent>()
                                    .MapTypesFromAssembly(typeof(TheBuilds).Assembly)
                                    .Build();
      }
   }

   ///<summary>This assembly's name, as a domain database records its version.</summary>
   internal static string AssemblyName => typeof(TheBuilds).Assembly.GetName().Name!;

   ///<summary>The TypeIds of this assembly's types, as the build whose type map is built maps them: see <see cref="TypeMapOf"/>.</summary>
#pragma warning disable CA1812 // Instantiated through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
   internal sealed class TypeIds : IAssemblyTypeMapper
#pragma warning restore CA1812
   {
      internal static readonly Lock Lock = new();

      ///<summary>The version of the build whose type map is built: set only while <see cref="Lock"/> is held.</summary>
      internal static int OfVersion { get; set; } = Version1;

      ///<summary>Whether the type map that is built maps the receipt book: set only while <see cref="Lock"/> is held.</summary>
      internal static bool MapsTheReceiptBook { get; set; } = true;

      public void Map(IAssemblyTypeMappingRegistrar map)
      {
         map.Map<ReceiptBookTevent.Created>("4c51c9f0-8f43-4c73-9f0b-2c3e7d2a9a01")
            .Map<ReceiptBookTevent.ReceiptAdded>("1f8e6b2d-5a77-4a0e-8c5e-6b2f3c9d8e02")
            .MapOpenGeneric(typeof(ReceiptBookTevent<>), "9a2d4e6f-1b3c-4d5e-8f70-a1b2c3d4e503")
            .Map<IReceiptTevent>("e3b1c2d4-5f60-4718-9a2b-3c4d5e6f7a04");
         if(MapsTheReceiptBook)
         {
            if(OfVersion == 0) map.Map<ReceiptBookAsOfVersion0>("c0a8e7d6-4b3a-4f29-8e1d-0c9b8a7f6e05");
            else map.Map<ReceiptBook>("c0a8e7d6-4b3a-4f29-8e1d-0c9b8a7f6e05");
         }

         if(OfVersion == 0)
            map.Map<FileReceiptAsOfVersion0>("7b6a5948-3726-4154-8e3f-2a1b0c9d8e06")
               .Map<ReceiptFiledAsOfVersion0>("2d3c4b5a-6978-4f6e-9d0c-1b2a3f4e5d07");
         else
            map.Map<FileReceipt>("7b6a5948-3726-4154-8e3f-2a1b0c9d8e06")
               .Map<ReceiptFiled>("2d3c4b5a-6978-4f6e-9d0c-1b2a3f4e5d07");
      }
   }
}
