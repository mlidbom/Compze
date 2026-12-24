using System.Text;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>When a tuery's handler fails, its caller gets a <see cref="TessageHandlerFailedException"/> that holds the type and the message<br/>
/// of the exception that failed the call, each in a property of its own. It is the same for a remote caller as for the endpoint<br/>
/// itself, which calls through its loopback, and for an asynchronous call as for a synchronous one.</summary>
public class Given_an_endpoint_whose_typermedia_handlers_fail : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   TypermediaClient _remoteCaller = null!;

   ///<summary>What the handler of <see cref="UnreliableTuery"/> does.</summary>
   Func<UnreliableResult> HandlerBehavior { get; init; } = () => new UnreliableResult();

   ///<summary>What each caller got: the remote one from an asynchronous and a synchronous call, then the endpoint itself from the same two.</summary>
   IReadOnlyList<TessageHandlerFailedException> CallerFailures { get; set; } = null!;

   protected override async Task InitializeAsyncInternal()
   {
      var endpoint = _host.RegisterEndpoint(new UnreliableEndpoint(HandlerBehavior));
      await _host.StartAsync();
      _remoteCaller = await MatrixTypermediaClient.ConnectToAsync(endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings());
      var loopback = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      CallerFailures =
      [
         await GetFailureAsync(_remoteCaller.Navigator),
         GetFailure(_remoteCaller.Navigator),
         await GetFailureAsync(loopback),
         GetFailure(loopback)
      ];

      static async Task<TessageHandlerFailedException> GetFailureAsync(IRemotableTypermediaNavigator navigator) =>
         (await InvokingAsync(() => navigator.GetAsync(new UnreliableTuery())).Must().ThrowAsync<TessageHandlerFailedException>()).Which;

      static TessageHandlerFailedException GetFailure(IRemotableTypermediaNavigator navigator) =>
         Invoking(() => navigator.Get(new UnreliableTuery())).Must().Throw<TessageHandlerFailedException>().Which;
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _remoteCaller.DisposeAsync();
      await _host.DisposeAsync();
   }

   void AssertEachCallerGets<TValue>(Func<TessageHandlerFailedException, TValue> value, TValue expected) =>
      CallerFailures.Select(value).Must().SequenceEqual(Enumerable.Repeat(expected, count: 4));

   public class because_the_handler_throws : Given_an_endpoint_whose_typermedia_handlers_fail
   {
      const string HandlerFailureMessage = "E5D07C31 the archive is locked";

      public because_the_handler_throws() => HandlerBehavior = OpenLockedArchive;

      static UnreliableResult OpenLockedArchive() => throw new ArchiveLockedException(HandlerFailureMessage);

      [PCT] public void each_caller_gets_the_full_name_of_the_exceptions_type() => AssertEachCallerGets(it => it.OriginalExceptionType, typeof(ArchiveLockedException).FullName!);
      [PCT] public void each_caller_gets_the_exceptions_message_alone() => AssertEachCallerGets(it => it.OriginalExceptionMessage, HandlerFailureMessage);

      [PCT] public void the_message_each_caller_shows_by_default_still_has_the_exceptions_type_message_and_stack_trace() =>
         CallerFailures.Must().Satisfy(failures => failures.All(it => it.Message.Contains(typeof(ArchiveLockedException).FullName!, StringComparison.Ordinal)
                                                                   && it.Message.Contains(HandlerFailureMessage, StringComparison.Ordinal)
                                                                   && it.Message.Contains(nameof(OpenLockedArchive), StringComparison.Ordinal)));
   }

   public class because_the_handler_throws_an_exception_whose_message_has_half_a_surrogate_pair : Given_an_endpoint_whose_typermedia_handlers_fail
   {
      const string EncodingFailureMessage = "The receiver could not encode its result or failure details as UTF-8 (EncoderFallbackException).";
      static string HalfASurrogatePair => char.ConvertFromUtf32(0x1F642)[..1];

      public because_the_handler_throws_an_exception_whose_message_has_half_a_surrogate_pair() =>
         HandlerBehavior = () => throw new ExceptionWithoutMessageInItsText(HalfASurrogatePair);

      [PCT] public void each_caller_gets_the_type_of_the_exception_that_the_encoding_failed_with() => AssertEachCallerGets(it => it.OriginalExceptionType, typeof(EncoderFallbackException).FullName!);

      //Asserts on the comparison, not on the message: a failed assertion that prints half a surrogate pair is lost from the test run's results.
      [PCT] public void each_caller_gets_a_message_that_says_that_the_failure_could_not_be_encoded() =>
         AssertEachCallerGets(it => it.OriginalExceptionMessage == EncodingFailureMessage, expected: true);
   }

   public class because_the_handler_throws_an_exception_whose_message_is_null : Given_an_endpoint_whose_typermedia_handlers_fail
   {
      public because_the_handler_throws_an_exception_whose_message_is_null() => HandlerBehavior = () => throw new ExceptionWithoutMessageInItsText(null!);

      [PCT] public void each_caller_gets_the_full_name_of_the_exceptions_type() => AssertEachCallerGets(it => it.OriginalExceptionType, typeof(ExceptionWithoutMessageInItsText).FullName!);
      [PCT] public void each_caller_gets_an_empty_message() => AssertEachCallerGets(it => it.OriginalExceptionMessage, "");
   }

   public class because_the_handlers_result_cannot_be_serialized : Given_an_endpoint_whose_typermedia_handlers_fail
   {
      const string SerializationFailureMessage = "90B2F6AE the result cannot be serialized";

      public because_the_handlers_result_cannot_be_serialized() =>
         HandlerBehavior = () => new UnreliableResult { SerializationFailure = new ArchiveLockedException(SerializationFailureMessage) };

      [PCT] public void each_caller_gets_the_full_name_of_the_type_of_the_exception_that_failed_the_serialization() =>
         AssertEachCallerGets(it => it.OriginalExceptionType, typeof(ArchiveLockedException).FullName!);

      [PCT] public void each_caller_gets_the_message_of_the_exception_that_failed_the_serialization() =>
         AssertEachCallerGets(it => it.OriginalExceptionMessage, SerializationFailureMessage);
   }

   sealed class UnreliableEndpoint(Func<UnreliableResult> handlerBehavior) : BestEffortEndpointDeclaration<UnreliableEndpoint>, IEndpointIdentity
   {
      readonly Func<UnreliableResult> _handlerBehavior = handlerBehavior;

      public static string Name => "Unreliable";
      public static EndpointId Id { get; } = new(Guid.Parse("e7eb8c03-de38-441b-8333-5dd5a2d76b20"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((UnreliableTuery _) => _handlerBehavior());
   }

   sealed class ArchiveLockedException(string message) : InvalidOperationException(message);

   ///<summary>Its message is exactly what it was created with, also null, and its <see cref="ToString"/> leaves the message out: so what<br/>
   /// the message is matters nowhere but in <see cref="TessageHandlerFailedException.OriginalExceptionMessage"/>.</summary>
   sealed class ExceptionWithoutMessageInItsText(string message) : Exception
   {
      public override string Message { get; } = message;
      public override string ToString() => nameof(ExceptionWithoutMessageInItsText);
   }
}
