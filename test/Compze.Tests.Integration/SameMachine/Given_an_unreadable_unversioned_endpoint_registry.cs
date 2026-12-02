using Compze.Hosting.SameMachine;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.xUnitBDD;

namespace Compze.Tests.Integration.SameMachine;

public class Given_an_unreadable_unversioned_endpoint_registry
{
   [XF] public void endpoints_discover_each_other_and_the_unversioned_registry_keeps_its_bytes()
   {
      var directory = Directory.CreateTempSubdirectory();
      const string registryName = "EndpointRegistry";
      var unversionedRegistry = Path.Combine(directory.FullName, registryName + ".mmf");
      var unversionedRegistryWithANameEndingInTheVersion = Path.Combine(directory.FullName, registryName + "_v1.mmf");
      byte[] originalBytes = [1, 0, 0, 0, 0xff]; // The unversioned file holds a length followed by that many bytes.
      try
      {
         File.WriteAllBytes(unversionedRegistry, originalBytes);
         File.WriteAllBytes(unversionedRegistryWithANameEndingInTheVersion, originalBytes);
         using var first = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(registryName, directory);
         using var second = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(registryName, directory);
         var firstAddress = new EndpointAddress(new Uri("compze.pipe://localhost/first"));
         var secondAddress = new EndpointAddress(new Uri("compze.pipe://localhost/second"));
         first.AnnounceEndpointAddress(EndpointId.New(), firstAddress);
         second.AnnounceEndpointAddress(EndpointId.New(), secondAddress);

         first.ServerEndpointAddresses.Must().Contain(secondAddress);
         second.ServerEndpointAddresses.Must().Contain(firstAddress);
         File.ReadAllBytes(unversionedRegistry).Must().SequenceEqual(originalBytes);
         File.ReadAllBytes(unversionedRegistryWithANameEndingInTheVersion).Must().SequenceEqual(originalBytes);
      }
      finally { directory.Delete(recursive: true); }
   }
}
