using Compze.DependencyInjection.Abstractions;

namespace Compze.Serialization.SystemTextJson.Wiring;

///<summary>Registers Compze's System.Text.Json serializers, one for each of Compze's components that keeps or sends a consumer's types.</summary>
///<remarks>A consumer's <see cref="System.Text.Json.Serialization.JsonConverterAttribute"/> chooses the format. For JSON its converter<br/>
/// handles directly, the converter owns type identification across renames and checking for unknown members. Nested values it delegates<br/>
/// to the serializer with the supplied options still use Compze's type map and strict reading. Compze's Newtonsoft serializer refuses<br/>
/// a write when it cannot honour the chosen converter.</remarks>
public static class SystemTextJsonSerializerRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the System.Text.Json implementation of the Tessaging pipeline's serializer<br/>
      /// (<see cref="Compze.Tessaging.TessageBus._internal.ITessagingSerializer"/>).</summary>
      public IComponentRegistrar SystemTextJsonTessagingSerializer() => @this.Register(_private.Tessaging.SystemTextJsonTessagingSerializer.RegisterWith);

      ///<summary>Registers the System.Text.Json implementation of the Typermedia conversation's serializer<br/>
      /// (<see cref="Compze.Tessaging.Typermedia._internal.ITypermediaSerializer"/>).</summary>
      public IComponentRegistrar SystemTextJsonTypermediaSerializer() => @this.Register(_private.Typermedia.SystemTextJsonTypermediaSerializer.RegisterWith);

      ///<summary>Registers the System.Text.Json implementation of the tevent store's serializer (<c>ITeventStoreSerializer</c>).</summary>
      public IComponentRegistrar SystemTextJsonTeventStoreSerializer() => _private.TeventStore.SystemTextJsonTeventStoreSerializer.RegisterWith(@this);

      ///<summary>Registers the System.Text.Json implementation of the document db's serializer<br/>
      /// (<see cref="Compze.Abstractions.Serialization._internal.IDocumentDbSerializer"/>).</summary>
      public IComponentRegistrar SystemTextJsonDocumentDbSerializer() => _private.DocumentDb.SystemTextJsonDocumentDbSerializer.RegisterWith(@this);

      ///<summary>Registers the System.Text.Json implementation of the serializer of taggregate snapshots<br/>
      /// (<see cref="Compze.Teventive.Taggregates._internal.ITaggregateSnapshotSerializer"/>).</summary>
      public IComponentRegistrar SystemTextJsonTaggregateSnapshotSerializer() => _private.TaggregateSnapshots.SystemTextJsonTaggregateSnapshotSerializer.RegisterWith(@this);
   }
}
