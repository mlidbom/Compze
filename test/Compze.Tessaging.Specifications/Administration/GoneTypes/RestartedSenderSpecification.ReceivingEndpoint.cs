using System.Threading.Channels;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

partial class RestartedSenderSpecification
{
   ///<summary>An endpoint that receives from the Sender, across its restarts.</summary>
   protected sealed class ReceivingEndpoint
   {
      readonly Func<TestingEndpointHost, ReceivingEndpoint, ExactlyOnceEndpoint> _register;
      readonly Channel<string> _handled = Channel.CreateUnbounded<string>();
      ExactlyOnceEndpoint? _endpoint;

      internal ReceivingEndpoint(EndpointId id, Func<TestingEndpointHost, ReceivingEndpoint, ExactlyOnceEndpoint> register)
      {
         Id = id;
         _register = register;
      }

      internal EndpointId Id { get; }

      ///<summary>Whether its code handles the tessages of this specification assembly, from its next start on.</summary>
      internal bool HandlesSpecificationTypes { get; set; } = true;

      internal void RegisterIn(TestingEndpointHost host) => _endpoint = _register(host, this);
      internal Task StopAsync() => _endpoint!.StopAsync();

      ///<summary>The next <paramref name="count"/> tessages it handles, in the order it handles them.</summary>
      internal async Task<IReadOnlyList<string>> NextHandledAsync(int count)
      {
         using var timeout = new CancellationTokenSource(Timeout);
         var handled = new List<string>();
         while(handled.Count < count) handled.Add(await _handled.Reader.ReadAsync(timeout.Token));
         return handled;
      }

      internal void RegisterTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle)
      {
         handle.ForTevent((IGuestTevent.Arrived it, IUnitOfWorkResolver _) => RecordAsync(it.Name));
         if(HandlesSpecificationTypes) handle.ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => RecordAsync($"tevent {it.Number}"));
      }

      internal void RegisterTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle)
      {
         if(HandlesSpecificationTypes) handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => RecordAsync($"tommand {it.Number}"));
      }

      Task RecordAsync(string tessage)
      {
         _handled.Writer.TryWrite(tessage);
         return Task.CompletedTask;
      }
   }

   sealed class ReceiverDeclaration(ReceivingEndpoint receiver) : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id { get; } = new(Guid.Parse("7be1d3f4-02c6-4e19-8f0a-5d9c3a7e6b21"));

      readonly ReceivingEndpoint _receiver = receiver;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(AvailableTypes.All);
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => _receiver.RegisterTeventHandlers(handle);
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => _receiver.RegisterTommandHandlers(handle);
   }

   sealed class OtherReceiverDeclaration(ReceivingEndpoint receiver) : ExactlyOnceEndpointDeclaration<OtherReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "OtherReceiver";
      public static EndpointId Id { get; } = new(Guid.Parse("e85c2b96-4a1d-4d73-b6c8-1f0e9d7a3c54"));

      readonly ReceivingEndpoint _receiver = receiver;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappingsOf(AvailableTypes.All);
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => _receiver.RegisterTeventHandlers(handle);
   }
}
