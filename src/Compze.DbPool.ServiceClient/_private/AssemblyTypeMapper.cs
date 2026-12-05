using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.DbPool.ServiceClient._private.AssemblyTypeMapper))]

namespace Compze.DbPool.ServiceClient._private;

///<summary>Maps the tommands a pool sends the DbPool service. Both ends map them: the service, and every process with a pool.</summary>
#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<OpenPool>("4f0c3a8e-6c55-4d0e-9f53-1f7a2b0b9d61")
         .Map<ReserveDatabase>("b7d2e9a4-31c8-4b6f-8e0d-5a9c7f1e2d43")
         .Map<ReserveDatabaseWithSchema>("ac5f44db-91f3-45fd-9a6c-82b57a850114")
         .Map<ReturnPool>("e1a6c4f2-9b3d-4c7e-a85f-0d2b6e8f4a19");
}
