using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging.Specifications.AssemblyTypeMapper))]

namespace Compze.Tessaging.Specifications;

///<summary>The type identity of this specification assembly's tessage types: an assembly declares exactly one mapper.</summary>
#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      Administration.GoneTypes.MergedTeventMappings.Declare(map);
      map.Map<GreetingTuery>("7e8158a9-4972-4bd3-a0a5-9b261e7e5e64")
         .Map<Lookup>("04c1d1a5-15e7-4905-8945-e9ad68e14690")
         .Map<Lookup.Found>("ded44080-68fe-4138-ac06-bfcc7c491fd1")
         .Map<Lookup.Missing>("2a8c5af9-a7a5-4104-a9dd-a45b889054b5")
         .Map<Greeting>("f69caf37-e216-4567-b9f1-c02a9078fde2")
         .Map<OptionalGreetingTuery>("4f80e044-7629-4f9b-a62a-e38b8fd99865")
         .Map<LookupTuery>("a1c9020b-58b2-4e4c-a466-d00324a45878")
         .Map<LookupTommand>("c963ef02-0379-45fd-82d5-16d77e413a58")
         .Map<VehicleResource>("a38e14bc-cd73-4581-95f7-f43f697e26e3")
         .Map<CarResource>("41419a1d-0c69-45ba-9373-1a5f61ad399e")
         .Map<TaxiResource>("99076388-ce05-49cd-85a4-2e982b2dd32c")
         .Map<GetTaxiTuery>("754dea91-81b0-4679-88b1-71af3ae024b2")
         .Map<ListTaxisTuery>("c3639ca7-fdd7-4efb-96c3-2a36ef5c72a9")
         .Map<OrderTaxiTommand>("0b61f468-8e8f-4a98-894b-496d308337b0")
         .Map<RegisterGreeterTommand>("8b7a82f3-9c2e-4f24-9a96-2f0d2af56a01")
         .Map<SharedTuery>("c93a55b7-30a1-4a35-b7c8-01c9d61d31e6")
         .Map<SecondEndpointOnlyTuery>("5f2f0f68-8a4e-4a2e-b7a2-38d8bd7fca10")
         .Map<LateEndpointTuery>("2a6de5cf-40b8-4f11-9c76-8f0e2f5f13b2")
         .Map<UnhandledTuery>("9d41c2b7-6a35-4a90-8f3e-5b7c1d20ae44")
         .Map<LoopbackTuery>("f3cbd981-02a5-4756-8fcc-70dc0f460f16")
         .Map<LoopbackTommand>("d990a03c-905c-4d5b-a3bd-38deb1c6d005")
         .Map<RecordCallDeadlineTommand>("a7d51a8e-ab37-41c5-9381-a6769ec1dd9b")
         .Map<ThrowingLoopbackTommand>("5aff0973-25c7-4e77-8159-81533b3f56b1")
         .Map<ExternalActionTommand>("9a3fd8aa-9042-4ae9-aa27-c43105c7c743")
         .Map<ExternalActionVoidTommand>("4402cd25-0ca2-4df4-9a3f-56d34e94c811")
         .Map<FailingExternalActionTommand>("2b69c8f7-10fe-4734-a2d9-3c8dbb2e8228")
         .Map<CancellableExternalActionTommand>("32a52328-ea15-4a8d-b821-c4dcbc2c34c7")
         .Map<RecordedExternalActionTommand>("50d28f40-b066-45b5-ac77-f5a39413e43c")
         .Map<UnreliableTuery>("4ab8859d-faee-4dd3-9299-2f3602ed5ad8")
         .Map<NumberTuery>("6c15f9a3-2d70-4e81-9b4c-73a0e5182fd6")
         .Map<AddTuery>("0b83d4e6-51c9-4a27-8e60-2f9d71c34b58")
         .Map<RecordNumberTommand>("f27a061b-9e34-4c85-b1d0-58e63a2790cf")
         .Map<RecordNumberVoidTommand>("9800db1e-f283-47ca-9ec3-1964c17634df")
         .Map<Typermedia.EndpointAddressed.ListRunningEditorsTuery>("9e40b1a0-c198-44e7-b1c4-5db202c74787")
         .Map<Typermedia.EndpointAddressed.GetDocumentTuery>("653f6202-13fc-4a6a-8250-84aaf0b8944a")
         .Map<Typermedia.EndpointAddressed.OpenDocumentTommand>("5d48f8c4-1346-4263-8a18-47f0b831ebf9")
         .Map<Typermedia.EndpointAddressed.CloseDocumentTommand>("10fce523-c8b6-472c-8688-b34b261d8b04")
         .Map<Typermedia.EndpointAddressed.PrintDocumentTommand>("953de83c-fae6-4262-9140-a79f00ada376")
         .Map<Typermedia.EndpointAddressed.ShowDocumentTommand>("eb54665b-7616-4655-a55c-fdf9aa379b07")
         .Map<Typermedia.EndpointAddressed.UnaddressedTuery>("4a333a1f-4581-44bd-a053-5ae0ca01704e")
         .Map<Administration.InvalidDeserializedIdentityTommand>("726d34a2-0115-4588-ba51-1ea080289435")
         .MapOpenGeneric(typeof(Administration.GoneTypes.Library.ArchiveTommand<>), "0e7aabcf-b55b-4559-9077-5634a282fec6")
         .MapOpenGeneric(typeof(Administration.GoneTypes.GuestArrivedWith<>), "8d3f0b62-c7e4-4951-a08f-2b9e6d174c35")
         .Map<Administration.GoneTypes.Library.Book>("592be354-7846-46d1-8f48-79c055f14dcd")
         .Map<Administration.GoneTypes.RegularArrived>("a03a8131-7631-4dc7-9b33-29ed0fafe136")
         .Map<Administration.GoneTypes.RecordedVisit>("5e2d9c40-b718-4f6a-83e5-d9047c1a6fb2")
         .Map<BestEffort.ICountTevent>("0aef23c6-552d-4ec9-8a44-39818ddab256")
         .Map<BestEffort.ICountTevent.Published>("6f666410-262b-40d2-8e55-24c1eed3e151")
         .Map<BestEffort.CountedPublication>("35aa1fb9-e982-48d0-a6dc-90838a38e9ee")
         .Map<TessageBus.TeventWithFailingSetter>("a09f7961-4552-4581-9e97-ecfb7ee8b7b3")
         .Map<AtLeastOnce.OutsideStep>("39318d9c-0f20-4e8a-b860-87d34469670b")
         .Map<AtLeastOnce.SynchronousOutsideStep>("24beb107-37e4-4d29-b233-77cf4eb6b948")
         .Map<NumberedExactlyOnceTommand>("5c9e1f74-3a28-4b6d-9e05-b7d41a26c83f")
         .Map<INumberTevent>("652b841f-6b5d-4914-8b0d-9f4b2884a62a")
         .Map<INumberTevent.Published>("d4a91c6e-2f57-4b38-8e0d-93c5b17a6f24")
         .Map<NumberedExactlyOnceTevent>("0b7f3e5a-9d26-4c81-a4e3-6f12c8d95b70")
         .Map<TessageBus.CancellationWaitingTommand>("6560d06b-b249-4f51-916b-ec0386e77808")
         .Map<TessageBus.UnhandledTommand>("d9bed99c-017b-4b48-a973-755a614a4f92")
         .Map<TessageBus.InlineTommand>("ce0c8ca5-79fb-4874-a8cc-ed2ebf7d4566")
         .Map<TessageBus.DeferredStep>("3b1f6c2e-8d47-4a95-b0e3-6f24c9a81d57")
         .Map<TessageBus.UnorderedStep>("085b5d1b-3d83-4072-8517-66c8d44bdd0a")
         .Map<TessageBus.OrderedStep>("cb47dbf4-2fab-4f73-80e8-a098b6065f83")
         .Map<TessageBus.UnorderedTommand>("fae88462-9233-4f6a-b448-b106d49f7d75")
         .Map<TessageBus.KeyedStep>("845d7a3a-e2d1-49c4-bd86-dbb6338390aa")
         .Map<TessageBus.KeyedOutsideStep>("204d654f-ba75-4071-8b88-3e27bb9750fe")
         .Map<TessageBus.IHandlingOrderTevent>("eee7c760-22ea-49ef-ac58-d3356f579184")
         .Map<TessageBus.IHandlingOrderTevent.Unordered>("15f99cbf-77d1-4234-9d2f-edff852829d1")
         .Map<TessageBus.UnorderedTevent>("5e55310c-b25a-4214-bce1-5a9fcabea642")
         .Map<TessageBus.IHandlingOrderTevent.WithOrderedHandler>("f9118d8f-1274-431f-8719-a60e5f2378a3")
         .Map<TessageBus.TeventWithOrderedHandler>("b7c62b65-2d64-4309-ae6e-0be750bdaf6f")
         .Map<TessageBus.OneSecondTransactionTimeoutStep>("f4d27090-4584-4f44-8d06-f4d81957268c")
         .Map<TessageBus.OneSecondTransactionTimeoutTommand>("77a6f7a8-bc82-4218-82ea-56cd628848f0")
         .Map<TessageBus.ITransactionTimeoutTevent>("e6d4b83a-baef-4fb3-b05b-e6cf2cdfbf33")
         .Map<TessageBus.ITransactionTimeoutTevent.WithOneSecondTimeoutForAllHandlers>("1dbab4ad-b678-417d-bab3-9f7146bf4b49")
         .Map<TessageBus.OneSecondTransactionTimeoutTevent>("22ab50b9-8f43-456e-9157-c8018fae3801")
         .Map<TessageBus.ITransactionTimeoutTevent.WithOneSecondTimeoutForOneHandler>("066e0844-517e-4d5a-949b-240b04b5ff22")
         .Map<TessageBus.TeventWithOneSecondTimeoutHandler>("190892b5-f650-4d7e-9529-440585254f99")
         .Map<TessageBus.DedicatedThreadCompletionStep>("1fa9a9be-cabe-4f62-9532-498a818b1b08")
         .Map<TessageBus.ITaskCompletionTevent>("d52aa9c1-cd0b-4d38-8db0-e1da04fbf8cc")
         .Map<TessageBus.ITaskCompletionTevent.WithFirstHandlerCompletingOnDedicatedThread>("fc76068b-5231-4a0a-b795-a8e614135e21")
         .Map<TessageBus.DedicatedThreadFirstHandlerCompletionTevent>("b023eb12-2893-41a2-acc4-b662fb5b30d5");
   }
}
#pragma warning restore CA1812

public static class TessagingSpecificationTypeMappings
{
   /// <summary>Requires the type identity of this specification assembly — its test message types.</summary>
   public static IComponentRegistrar RequireTessagingSpecificationTypeMappings(this IComponentRegistrar @this)
      => @this.RequireMappedTypesFromAssemblyContaining<AssemblyTypeMapper>();
}
