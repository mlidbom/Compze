using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>
/// A <see cref="TestingEndpointHost"/> whose receiving endpoint gives up on each tommand and tevent the sending endpoint sends it at
/// its first failed try, and marks it failed. A specification that means a tessage's handling to fail awaits that failure with
/// <see cref="TestingEndpointHost.AwaitHandlingFailureAsync{TTessage}"/>, and disposing the host then doesn't rethrow it. A
/// failure no specification awaited, disposing the host still rethrows.
///</summary>
public class Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _sendingEndpoint;
   bool _hostIsDisposed;
   IReadOnlyList<string> _messagesOfWhatDisposingTheHostThrew = [];

   public Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles()
   {
      _sendingEndpoint = _host.RegisterEndpoint(new SendingEndpoint());
      _host.RegisterEndpoint(new ReceivingEndpoint());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(!_hostIsDisposed) await _host.DisposeAsync();
   }

   protected TestingEndpointHost Host => _host;

   protected IReadOnlyList<string> MessagesOfWhatDisposingTheHostThrew => _messagesOfWhatDisposingTheHostThrew;

   protected async Task SendTheTommandAsync(int number) =>
      await _sendingEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new TommandWhoseHandlerFails(number));

   protected async Task PublishTheTeventAsync(int number) =>
      await _sendingEndpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new TeventWhoseHandlerFails(number));

   protected async Task DisposeTheHostAsync()
   {
      _hostIsDisposed = true;
      try
      {
         await _host.DisposeAsync();
      }
      catch(AggregateException exception)
      {
         _messagesOfWhatDisposingTheHostThrew = [.. exception.Flatten().InnerExceptions.Select(it => it.Message)];
      }
   }

   protected static string MessageOfTheFailureOfTheTommand(int number) => $"The handler of tommand {number} failed on purpose.";
   protected static string MessageOfTheFailureOfTheTevent(int number) => $"The handler of tevent {number} failed on purpose.";

   public class when_the_specification_awaits_the_failure_of_a_tommand_type_with_none_sent : Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles
   {
      TimeoutException _whatAwaitingThrew = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _whatAwaitingThrew = (await InvokingAsync(() => Host.AwaitHandlingFailureAsync<TommandWhoseHandlerFails>(TimeSpan.FromSeconds(1))).Must().ThrowAsync<TimeoutException>()).Which;
         await DisposeTheHostAsync();
      }

      [PCT] public void awaiting_it_throws_a_TimeoutException_naming_the_tommand_type() => _whatAwaitingThrew.Message.Must().Contain(nameof(TommandWhoseHandlerFails));
      [PCT] public void disposing_the_host_rethrows_nothing() => MessagesOfWhatDisposingTheHostThrew.Must().BeEmpty();
   }

   public class after_the_sending_endpoint_sent_a_tommand : Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendTheTommandAsync(1);
      }

      public class when_the_specification_awaits_the_failure_of_the_tommands_type : after_the_sending_endpoint_sent_a_tommand
      {
         EndpointHandlingFailure _failure = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _failure = await Host.AwaitHandlingFailureAsync<TommandWhoseHandlerFails>();
            await DisposeTheHostAsync();
         }

         [PCT] public void the_failure_holds_the_exception_the_tommands_handler_threw() => _failure.Exception.Message.Must().Be(MessageOfTheFailureOfTheTommand(1));
         [PCT] public void the_failure_names_the_receiving_endpoint_as_the_endpoint_that_marked_the_tommand_failed() => _failure.Endpoint.Must().Be(ReceivingEndpoint.Id);
         [PCT] public void disposing_the_host_rethrows_nothing() => MessagesOfWhatDisposingTheHostThrew.Must().BeEmpty();
      }

      public class when_the_specification_awaits_the_failure_of_an_interface_the_tommand_implements : after_the_sending_endpoint_sent_a_tommand
      {
         EndpointHandlingFailure _failure = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _failure = await Host.AwaitHandlingFailureAsync<ITommandWhoseHandlerFails>();
            await DisposeTheHostAsync();
         }

         [PCT] public void the_failure_holds_the_exception_the_tommands_handler_threw() => _failure.Exception.Message.Must().Be(MessageOfTheFailureOfTheTommand(1));
         [PCT] public void disposing_the_host_rethrows_nothing() => MessagesOfWhatDisposingTheHostThrew.Must().BeEmpty();
      }

      public class when_the_specification_awaits_no_failure : after_the_sending_endpoint_sent_a_tommand
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await DisposeTheHostAsync();
         }

         [PCT] public void disposing_the_host_rethrows_the_exception_the_tommands_handler_threw() =>
            MessagesOfWhatDisposingTheHostThrew.Must().SequenceEqual([MessageOfTheFailureOfTheTommand(1)]);
      }

      public class and_then_a_second_tommand : after_the_sending_endpoint_sent_a_tommand
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await SendTheTommandAsync(2);
         }

         public class when_the_specification_awaits_the_failure_of_the_tommands_type_once : and_then_a_second_tommand
         {
            EndpointHandlingFailure _failure = null!;

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               _failure = await Host.AwaitHandlingFailureAsync<TommandWhoseHandlerFails>();
               await DisposeTheHostAsync();
            }

            [PCT] public void the_failure_is_the_first_tommands() => _failure.Exception.Message.Must().Be(MessageOfTheFailureOfTheTommand(1));
            [PCT] public void disposing_the_host_rethrows_the_exception_the_second_tommands_handler_threw() =>
               MessagesOfWhatDisposingTheHostThrew.Must().SequenceEqual([MessageOfTheFailureOfTheTommand(2)]);
         }
      }
   }

   public class after_the_sending_endpoint_published_a_tevent : Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await PublishTheTeventAsync(1);
      }

      public class when_the_specification_awaits_the_failure_of_an_interface_the_tevent_implements : after_the_sending_endpoint_published_a_tevent
      {
         EndpointHandlingFailure _failure = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _failure = await Host.AwaitHandlingFailureAsync<ISampleTevent.WhoseHandlerFails>();
            await DisposeTheHostAsync();
         }

         [PCT] public void the_failure_holds_the_exception_the_tevents_handler_threw() => _failure.Exception.Message.Must().Be(MessageOfTheFailureOfTheTevent(1));
         [PCT] public void disposing_the_host_rethrows_nothing() => MessagesOfWhatDisposingTheHostThrew.Must().BeEmpty();
      }
   }

   sealed class SendingEndpoint : ExactlyOnceEndpointDeclaration<SendingEndpoint>, IEndpointIdentity
   {
      public static string Name => "Sending";
      public static EndpointId Id { get; } = new(Guid.Parse("4c2f8d61-7a35-4e90-b1d8-0e6a95c37f24"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   sealed class ReceivingEndpoint : ExactlyOnceEndpointDeclaration<ReceivingEndpoint>, IEndpointIdentity
   {
      public static string Name => "Receiving";
      public static EndpointId Id { get; } = new(Guid.Parse("b9e04a17-3c6d-4f28-8a51-d7f23e6c90b5"));
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((TommandWhoseHandlerFails tommand, IUnitOfWorkResolver _) =>
                        Task.FromException(new HandlerFailedOnPurposeException(MessageOfTheFailureOfTheTommand(tommand.Number))));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((ISampleTevent.WhoseHandlerFails tevent, IUnitOfWorkResolver _) =>
                       Task.FromException(new HandlerFailedOnPurposeException(MessageOfTheFailureOfTheTevent(tevent.Number))));
   }

   protected internal interface ITommandWhoseHandlerFails : IExactlyOnceTommand
   {
      int Number { get; }
   }

   protected internal class TommandWhoseHandlerFails : Remotable.ExactlyOnce.Tommand, ITommandWhoseHandlerFails
   {
      // ReSharper disable once UnusedMember.Global Used by the serializer.
      public TommandWhoseHandlerFails() {}
      public TommandWhoseHandlerFails(int number) => Number = number;

      // ReSharper disable once PropertyCanBeMadeInitOnly.Global serialization...
      public int Number { get; set; }
   }

   ///<summary>The tevents the specification publishes, each numbered.</summary>
   protected internal interface ISampleTevent : IExactlyOnceTevent
   {
      int Number { get; }

      ///<summary>A tevent whose handler on the receiving endpoint fails.</summary>
      interface WhoseHandlerFails : ISampleTevent;
   }

   protected internal class TeventWhoseHandlerFails : ISampleTevent.WhoseHandlerFails
   {
      // ReSharper disable once UnusedMember.Global Used by the serializer.
      public TeventWhoseHandlerFails() {}
      public TeventWhoseHandlerFails(int number) => Number = number;

      // ReSharper disable PropertyCanBeMadeInitOnly.Global serialization...
      public TessageId Id { get; set; } = TessageId.New();
      public int Number { get; set; }
      // ReSharper restore PropertyCanBeMadeInitOnly.Global
   }

   class HandlerFailedOnPurposeException(string message) : Exception(message);
}
