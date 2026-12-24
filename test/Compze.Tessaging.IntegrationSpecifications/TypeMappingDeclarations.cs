using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging.IntegrationSpecifications.AssemblyTypeMapper))]

namespace Compze.Tessaging.IntegrationSpecifications;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      Serialization.RunTapi.Declare(map);
      map.Map<Serialization.When_an_endpoint_sends_a_union.RouteDelivery>("61bfadff-bbb2-4664-8143-0428f31ae19a")
         .Map<Serialization.StreetAddress>("0a386028-d872-4b75-aba9-971174939454")
         .Map<Serialization.CollectAtDepot>("4c2c6945-cc28-4ccb-bb48-f5d7a0cc83d0")
         .Map<ProductionSchemaCreation.Given_two_exactly_once_endpoints_restarted_on_their_domain_databases.SecondEndpointTommand>("805addcc-3ba8-4635-8c4e-58b29f5dcf29")
         .Map<ProductionSchemaCreation.Given_two_exactly_once_endpoints_restarted_on_their_domain_databases.FirstEndpointReplyTommand>("df567da4-1916-4e3d-a133-17381d05cff8")
         .Map<ProductionSchemaCreation.Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once.JoinerTommand>("2095307d-d796-43d7-9e28-1fd661d92719")
         .Map<Serialization.When_an_endpoint_sends_a_union.ConfirmRoute>("53cea834-2eb8-47d1-82fe-e1eba4b4592d")
         .Map<Serialization.When_an_endpoint_sends_a_union.ConfirmedRoute>("1959f0cf-a122-4ed1-aa25-b839bd35c004")
         .Map<Readiness.LateEndpointExactlyOnceTommand>("b8f4a2d6-91c7-4e83-a5f0-6d2b9c41e758")
         .Map<Readiness.LateEndpointTuery>("4c7e19a3-d582-4b60-9f14-8a3d5e72c091")
         .Map<SharedDomainDatabases.SecondNeighborTommand>("a92c5e17-6b04-4d38-8f2a-31c7e9d05b46")
         .Map<SharedDomainDatabases.FirstNeighborReplyTommand>("d51f38c0-27a9-4e65-b3d8-94e0a6f172c5")
         .Map<ProcessHandover.AppendMeaningTommand>("3e9d1f62-7b4a-4c85-9f20-6a1d8e5b7c43")
         .Map<ProcessHandover.VocabMeaningTuery>("7a4c2e91-5d08-4b6f-9e13-c82f60d4a5b7")
         .Map<EndpointLifecycle.IPublisherStartTevent>("ac1e68e5-7436-4d4b-9546-a39175ccd2d8")
         .Map<EndpointLifecycle.IPublisherStartTevent.Claimed>("8b51e0c4-3d79-4f26-a1e8-5c2f94d07b63")
         .Map<EndpointLifecycle.PublishedWhenClaimed>("f0c37a95-6e12-4b48-8d9f-27a4e1b6c58d")
         .Map<ProductionSchemaCreation.Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap.SecondEndpointTommand>("fa1c3df9-c750-4601-89ce-c15135a97e54")
         .Map<ProductionSchemaCreation.Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap.FirstEndpointReplyTommand>("8c0ed590-2517-4599-a552-ac6d765ca07d")
         .Map<LocalTypermedia.Navigator_specification.GetUserTuery>("dec2aa55-eb86-4b37-ac6a-e7cd4987ff4b")
         .Map<LocalTypermedia.Navigator_specification.RegisterUserTypermediaTommand>("0a6eb5a4-13b9-419c-a145-d6cd3df5c420")
         .Map<LocalTypermedia.Navigator_specification.UserApiStartPageTuery>("c270b8eb-b4e1-4bd8-b0de-dae0e2eb14ce")
         .Map<LocalTypermedia.Navigator_specification.UserRegisteredConfirmationResource>("4ac96e70-aff6-45d4-9240-c1f556e7bb47")
         .Map<SameMachine.Given_two_hosts_sharing_an_interprocess_registry_where_the_receiving_host_starts_last.ReconciliationTommand>("f0a1c9e4-6a4b-4a37-9b39-4dd23a2b81c7")
         .Map<AcrossMachines.Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.ResponderIdentityTuery>("f35a5330-01b7-4d77-83b5-bd773f40c791")
         .Map<EndpointLifecycle.BestEffortEndpointInstances.EndpointInstances.RespondingInstanceTuery>("4d8b2f60-91e3-4a57-bc1d-6e09f3a7d218")
         .Map<EndpointLifecycle.BestEffortEndpointInstances.EndpointInstances.NewerInstanceOnlyTuery>("a95c3e17-0b6d-4f28-8e41-d7f2b60c93a5")
         .Map<EndpointLifecycle.BestEffortEndpointInstances.When_the_older_instance_stops_after_a_newer_instance_started_in_its_process.AdditionalEndpointOnlyTuery>("02dbdcf4-787d-4df9-99e2-3332a0196f01")
         .Map<Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia.ResponderIdentityTuery>("e94d17b6-3a82-4c05-bd61-f72a08c95e34")
         .Map<Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia.UnhandledTuery>("64c5bca7-3722-4033-a6e3-3702758aab1f")
         .Map<Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia.RegisterGreetingTypermediaTommand>("516f8ea2-d90c-47b3-a1e8-b64d20c7f9a8")
         .Map<Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia.GreetingRegisteredConfirmationResource>("07a3c5d8-fb21-4e96-8c04-9d15e7b62af3")
         .Map<Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia.RegisterGreetingWithFlourishTommand>("222cb68f-8a54-4eb6-bf67-479c8c99540c")
         .Map<Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia.AsyncRegisterGreetingTommand>("ed5dbe46-4cd1-4eb5-a07a-4b2e74570adb")
         .Map<Hosting.Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions.PersistenceProbeTommand>("ae78cab1-c15a-42b3-b9f6-fea11960a337")
         .Map<Hosting.Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.SelfSentTommand>("8f4c2a17-9e5b-4d38-a6c1-53e2b09d47f6")
         .Map<Hosting.Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.DependencyResolvingTommand>("3e3bbbde-e60a-4f9d-9e01-3eb029774b4f")
         .Map<Hosting.Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.FailingHandlerTommand>("3d9f61c8-2b74-4e0a-9c15-8a4b7e26d5f1")
         .Map<Hosting.Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.IFailingHandlerTommand>("6e1b4f3a-92c7-4d05-a8e6-3f70c1d29b84")
         .Map<Hosting.Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.FailingHandlerTommand>("a3d85c20-1f6e-4b97-9c42-e8b07d6153fa")
         .Map<Hosting.Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.ISampleTevent>("6aeeabad-75eb-418a-bef0-bdee8d5e4bf1")
         .Map<Hosting.Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.ISampleTevent.WithFailingHandler>("0f9c27e5-b4a8-4136-8d7f-52e1a6c09b3d")
         .Map<Hosting.Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.FailingHandlerTevent>("d47a1e96-58b3-4f2c-a0e9-71c6b83d24f5")
         .Map<Hosting.Given_a_best_effort_endpoint_serving_typermedia_to_a_remote_client.GetUserTuery>("337c7aba-a875-4271-9fcd-b511349d8886")
         .Map<Hosting.Given_a_best_effort_endpoint_serving_typermedia_to_a_remote_client.RegisterUserTypermediaTommand>("62561306-d74a-4c6a-ae0a-cd3e9ce9ddee")
         .Map<Hosting.Given_a_best_effort_endpoint_serving_typermedia_to_a_remote_client.UserRegisteredConfirmationResource>("06eac6b0-3623-4061-a057-87e893547812")
         .Map<WithEveryThreadPoolThreadHeld.The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackResult>("f9dbdce6-9551-4325-b4c7-a52ca5ec96b4")
         .Map<WithEveryThreadPoolThreadHeld.The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackTuery>("2e7fb83d-8294-42b6-bfb5-40daf499bab8")
         .Map<WithEveryThreadPoolThreadHeld.The_remotable_typermedia_navigator_calling_its_own_endpoint.WaitForCallCancellationTuery>("76d58bb9-c4c2-45e6-8986-f07c447f435f")
         .Map<WithEveryThreadPoolThreadHeld.The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackResultTommand>("ae4c607e-9d9d-4f72-bb78-030ded5f13cb")
         .Map<WithEveryThreadPoolThreadHeld.The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackVoidTommand>("3e324622-3b71-4c3f-8ec4-e5fb2c8d87c8")
         .Map<TypeMappings.IIntegrationBestEffortTevent>("3b6f0e42-9d17-4c8a-b5e1-72a4c09d6f13")
         .Map<TypeMappings.IntegrationBestEffortTevent>("c8e25a71-40b9-4f6d-9e23-5d1a87b4c690")
         .Map<TypeMappings.IntegrationTuery>("e41d97c3-6a58-4b20-8f74-19c3b5e0a2d8")
         .Map<TypeMappings.TeventWithUnmappedSupertype>("7a90c4e6-1b23-4d85-a6f9-e0d2b7c51438")
         .MapOpenGeneric(typeof(TypeMappings.IContravariantTevent<>), "52d8b1f0-e7a4-4c39-9b06-a3f61c2e8d75")
         .Map<TypeMappings.ContravariantTevent>("f6c3a2d9-58e1-4b07-8d4a-0e9b76f13c52")
         .Map<EndpointLifecycle.Given_an_exactly_once_endpoint_whose_placed_orders_are_observed.IOrderTevent>("fd916c14-b175-4ae0-b51e-b56d292156a9")
         .Map<EndpointLifecycle.Given_an_exactly_once_endpoint_whose_placed_orders_are_observed.IOrderTevent.IPlaced>("b1a7069e-fe56-4fd1-afdb-c2264ed80960")
         .Map<EndpointLifecycle.Given_an_exactly_once_endpoint_whose_placed_orders_are_observed.OrderPlaced>("c3239b06-118c-48fa-b296-9b93df4ce953");
   }
}
