using System.Net;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Hosting;
using Compze.Hosting.AcrossMachines;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Transport.Tcp;
using Compze.Tessaging.Typermedia;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.AcrossMachines.Lab;

///<summary>Serves <see cref="RemoteLabTuery"/> over TCP. Writes its address to a file for direct<br/>
/// connections and optionally announces it through <see cref="LabRegistry"/>.</summary>
static class LabEndpoint
{
   ///<summary>Hosts the lab endpoint, listening on <paramref name="listenAddress"/>, an address of this machine that the machine<br/>
   /// conversing with it can connect to, and writes the endpoint's address to <paramref name="addressFile"/> once it listens.<br/>
   /// With <paramref name="registryServerAddress"/>, the endpoint participates in the lab registry on the registry server<br/>
   /// there, which need not be up yet. Serves until the process receives a stop request (Ctrl+C) or is killed.</summary>
   public static async Task ServeAsync(IPAddress listenAddress, FileInfo addressFile, IPEndPoint? registryServerAddress)
   {
      await using var registry = registryServerAddress is null ? null : NetworkEndpointRegistry.Open(LabRegistry.Name, registryServerAddress);
      var host = EndpointHost.Production.Create(() => new MicrosoftContainerBuilder());
      await using(host)
      {
         var endpoint = host.RegisterEndpoint(new Declaration(), new Environment(listenAddress, registry));
         await host.StartAsync();

         await File.WriteAllTextAsync(addressFile.FullName, endpoint.Address!.ToString());
         Console.WriteLine($"The lab endpoint listens at {endpoint.Address} in {System.Environment.MachineName}.");

         await AwaitStopRequestAsync();
      }
   }

   static Task AwaitStopRequestAsync()
   {
      var stopRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      Console.CancelKeyPress += (_, cancelKeyPress) =>
      {
         cancelKeyPress.Cancel = true; //The process ends by returning from Main, with the endpoint stopped, not by being terminated here.
         stopRequested.TrySetResult();
      };
      return stopRequested.Task;
   }

   class Declaration : BestEffortEndpointDeclaration<LabEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<RemoteLabTuery>();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery<RemoteLabTuery, LabResponse>(async (tuery, _) =>
         {
            await Task.Delay(tuery.AnswerAfter);
            return new LabResponse(answeredByMachine: System.Environment.MachineName, payload: new string('x', tuery.AnswerPayloadCharacters));
         });
   }

   ///<summary>The lab endpoint's environment: the TCP transport listening on the address the program was given, Compze's<br/>
   /// serialization, and participation in the lab registry when the program was given its registry server's address.</summary>
   class Environment : IEndpointEnvironment
   {
      readonly IPAddress _listenAddress;
      readonly NetworkEndpointRegistry? _registry;

      internal Environment(IPAddress listenAddress, NetworkEndpointRegistry? registry)
      {
         _listenAddress = listenAddress;
         _registry = registry;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TcpEndpointTransport(_listenAddress);
         if(_registry != null) endpointBuilder.ParticipateIn(_registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {} //Never called: the lab endpoint is a best-effort endpoint, which has no domain database.
   }
}
