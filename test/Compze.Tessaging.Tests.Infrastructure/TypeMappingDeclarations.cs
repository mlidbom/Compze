using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging.Tests.Infrastructure.AssemblyTypeMapper))]

namespace Compze.Tessaging.Tests.Infrastructure;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      map.MapOpenGeneric(typeof(Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyShopTevent<>), "9c49cbad-e4a0-4128-8bf5-47101af43d50")
         .MapOpenGeneric(typeof(Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.IMyShopTevent<>), "39041add-b388-4e23-95ee-c22261a89bae")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.IMyPaymentTevent>("95f19089-ba0a-4bd7-99ef-4a7e68e17865")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.IMyPaymentTevent.Received>("91db1fa3-d379-4485-9904-0e8a7a21566f")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.IMyPriceTevent>("00c34b56-8b34-4525-940b-a42c03989196")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.IMyPriceTevent.Quoted>("a0497b9f-4809-4410-a216-a387469a9eb6")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyBestEffortTevent>("fb494e66-b567-4801-86d1-9109c63f6ab3")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyAtMostOnceTypermediaTommandWithResult>("ff9beeb1-9ede-43a5-9f7e-64ac0dccaf16")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyReceivePaymentTommand>("baf70b73-2909-4072-8c02-1ae0d35a629c")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyExactlyOnceTevent>("4f37723d-f981-4aff-9a8c-e0c3ee53b568")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyExactlyOnceTommand>("c0233a55-955f-4ec9-b0dc-376f1c8b1f9a")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.RemoteExactlyOnceTommand>("13d2b39c-8ec5-4646-bb69-0fa3685f0612")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyUnhandledExactlyOnceTommand>("2a6e5bba-1bfb-4461-b96e-0ffd4c86c8df")
         .Map<Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyTuery>("c4f84bc9-82e2-4ba5-8840-585ede693d69");
   }
}
