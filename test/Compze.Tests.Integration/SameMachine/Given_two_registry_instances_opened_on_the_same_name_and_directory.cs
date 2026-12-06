using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Hosting.SameMachine;
using Compze.Internals.SystemCE.DiagnosticsCE;
using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.xUnitBDD;

namespace Compze.Tests.Integration.SameMachine;

public class Given_two_registry_instances_opened_on_the_same_name_and_directory : UniversalTestBase
{
   readonly EndpointRegistryInATemporaryDirectory _registry = new();
   readonly InterprocessEndpointRegistry _registryInTheReadingRole;
   readonly EndpointId _endpointId = EndpointId.New();
   readonly EndpointAddress _address = new(new Uri("compze.pipe://localhost/Compze.registry-spec"));

   public Given_two_registry_instances_opened_on_the_same_name_and_directory() => _registryInTheReadingRole = _registry.OpenAnotherInstance();

   InterprocessEndpointRegistry RegistryInTheAnnouncingRole => _registry.Registry;

   protected override void DisposeInternal()
   {
      _registryInTheReadingRole.Dispose();
      _registry.Dispose();
   }

   public class after_the_announcing_instance_announces_an_endpoint_address : Given_two_registry_instances_opened_on_the_same_name_and_directory
   {
      public after_the_announcing_instance_announces_an_endpoint_address() =>
         RegistryInTheAnnouncingRole.AnnounceEndpointAddress(_endpointId, _address, ProcessIdentity.OfCurrentProcess);

      [XF] public void the_reading_instance_lists_the_address() => _registryInTheReadingRole.ServerEndpointAddresses.Must().Contain(_address);
      [XF] public void the_announcing_instance_lists_the_address() => RegistryInTheAnnouncingRole.ServerEndpointAddresses.Must().Contain(_address);

      [XF] public void an_instance_opened_afterwards_lists_the_address()
      {
         using var registryOpenedAfterTheAnnouncement = _registry.OpenAnotherInstance();
         registryOpenedAfterTheAnnouncement.ServerEndpointAddresses.Must().Contain(_address);
      }

      public class and_then_retracts_the_endpoint_address : after_the_announcing_instance_announces_an_endpoint_address
      {
         public and_then_retracts_the_endpoint_address() => RegistryInTheAnnouncingRole.RetractEndpointAddress(_endpointId, _address);

         [XF] public void no_address_is_listed() => _registryInTheReadingRole.ServerEndpointAddresses.Must().BeEmpty();
      }

      public class and_then_the_endpoint_is_retracted_on_behalf_of_a_process_that_announced_it_before_this_one : after_the_announcing_instance_announces_an_endpoint_address
      {
         //A process with our id but started a minute earlier: another process, as the one an endpoint is handed over from is.
         static readonly ProcessIdentity PreviousProcess = new(Environment.ProcessId, ProcessIdentity.OfCurrentProcess.StartTime - TimeSpan.FromMinutes(1));

         public and_then_the_endpoint_is_retracted_on_behalf_of_a_process_that_announced_it_before_this_one() =>
            RegistryInTheAnnouncingRole.RetractEndpointAddress(_endpointId, _address, PreviousProcess);

         [XF] public void the_address_this_process_announced_is_still_listed() => _registryInTheReadingRole.ServerEndpointAddresses.Must().Contain(_address);
      }

      public class and_then_announces_a_new_address_for_the_same_endpoint : after_the_announcing_instance_announces_an_endpoint_address
      {
         readonly EndpointAddress _replacementAddress = new(new Uri("compze.pipe://localhost/Compze.registry-spec-replacement"));

         public and_then_announces_a_new_address_for_the_same_endpoint() =>
            RegistryInTheAnnouncingRole.AnnounceEndpointAddress(_endpointId, _replacementAddress, ProcessIdentity.OfCurrentProcess);

         [XF] public void only_the_new_address_is_listed() => _registryInTheReadingRole.ServerEndpointAddresses.Single().Must().Be(_replacementAddress);

         ///<summary>What the older of two instances of the endpoint in one process does when it stops after the newer one started.</summary>
         public class and_then_retracts_the_first_address : and_then_announces_a_new_address_for_the_same_endpoint
         {
            public and_then_retracts_the_first_address() => RegistryInTheAnnouncingRole.RetractEndpointAddress(_endpointId, _address);

            [XF] public void the_new_address_is_still_listed() => _registryInTheReadingRole.ServerEndpointAddresses.Single().Must().Be(_replacementAddress);
         }
      }
   }

   public class after_an_address_is_announced_whose_announcing_process_is_no_longer_running : Given_two_registry_instances_opened_on_the_same_name_and_directory
   {
      //A process with our id but started a minute earlier identifies a process that has exited and whose id the OS has since reused — the reuse case the start-time disambiguator exists for. The minute is well beyond the reader-skew tolerance that lets two readers agree they see the same live process.
      public after_an_address_is_announced_whose_announcing_process_is_no_longer_running() =>
         RegistryInTheAnnouncingRole.AnnounceEndpointAddress(_endpointId, _address, new ProcessIdentity(Environment.ProcessId, ProcessIdentity.OfCurrentProcess.StartTime - TimeSpan.FromMinutes(1)));

      [XF] public void the_address_is_not_listed() => _registryInTheReadingRole.ServerEndpointAddresses.Must().BeEmpty();

      public class and_a_live_address_is_announced_afterwards : after_an_address_is_announced_whose_announcing_process_is_no_longer_running
      {
         readonly EndpointId _liveEndpointId = EndpointId.New();
         readonly EndpointAddress _liveAddress = new(new Uri("compze.pipe://localhost/Compze.registry-spec-live"));

         public and_a_live_address_is_announced_afterwards() =>
            RegistryInTheAnnouncingRole.AnnounceEndpointAddress(_liveEndpointId, _liveAddress, ProcessIdentity.OfCurrentProcess);

         [XF] public void only_the_live_address_is_listed() => _registryInTheReadingRole.ServerEndpointAddresses.Single().Must().Be(_liveAddress);
      }
   }
}
