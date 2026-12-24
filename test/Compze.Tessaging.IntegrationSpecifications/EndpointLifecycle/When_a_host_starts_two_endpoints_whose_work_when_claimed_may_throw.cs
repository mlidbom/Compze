using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.SystemBX;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

///<summary>A host starts two exactly-once endpoints, whose work when claimed (<see cref="ExactlyOnceEndpointBuilder.OnClaimed"/>) throws an<br/>
/// <see cref="IOException"/> of each endpoint's own when the specification says so. The host's start throws an <see cref="AggregateException"/><br/>
/// of the failures, whose message names each endpoint that failed to start, with its failure's type and message.</summary>
public abstract class When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   private protected AggregateException StartupException = null!;

   private protected When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw(bool failFirstClaim, bool failSecondClaim)
   {
      _host.RegisterEndpoint(new FirstEndpoint(failFirstClaim));
      _host.RegisterEndpoint(new SecondEndpoint(failSecondClaim));
   }

   protected override async Task InitializeAsyncInternal() =>
      StartupException = (await InvokingAsync(() => _host.StartAsync()).Must().ThrowAsync<AggregateException>()).Which;

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   public class and_the_work_of_the_first_throws() : When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw(failFirstClaim: true, failSecondClaim: false)
   {
      [PCT] public void the_start_throws_an_AggregateException_holding_the_IOException_of_the_first_alone() =>
         StartupException.InnerExceptions.Must().Satisfy(it => it is [IOException { Message: FirstEndpoint.Failure }]);

      [PCT] public void its_message_names_the_first_with_the_type_and_the_message_of_its_failure() =>
         StartupException.Message.Must().Satisfy(it => it.ContainsOrdinal($"'{FirstEndpoint.Name}'") && it.ContainsOrdinal(nameof(IOException)) && it.ContainsOrdinal(FirstEndpoint.Failure));

      [PCT] public void its_message_doesnt_name_the_second_which_started() => StartupException.Message.Must().Satisfy(it => !it.ContainsOrdinal($"'{SecondEndpoint.Name}'"));
   }

   public class and_the_work_of_both_throws() : When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw(failFirstClaim: true, failSecondClaim: true)
   {
      [PCT] public async Task disposing_the_host_after_both_outboxes_started_throws_nothing() =>
         ((await _host.DisposeAndCaptureFailureAsync())?.ToString()).Must().BeNull();

      [PCT] public void the_start_throws_an_AggregateException_holding_the_IOException_of_each() =>
         StartupException.InnerExceptions.Select(it => it.Message).Must().Satisfy(it => it.Order().SequenceEqual(new[] { FirstEndpoint.Failure, SecondEndpoint.Failure }.Order()));

      [PCT] public void its_message_names_both_with_the_type_and_the_message_of_each_ones_failure() =>
         StartupException.Message.Must().Satisfy(it => it.ContainsOrdinal($"'{FirstEndpoint.Name}'") && it.ContainsOrdinal(FirstEndpoint.Failure)
                                                     && it.ContainsOrdinal($"'{SecondEndpoint.Name}'") && it.ContainsOrdinal(SecondEndpoint.Failure)
                                                     && it.ContainsOrdinal(nameof(IOException)));
   }

   sealed class FirstEndpoint : ExactlyOnceEndpointDeclaration<FirstEndpoint>, IEndpointIdentity
   {
      internal const string Failure = "The first's work when claimed failed: its file is in use.";
      readonly bool _failClaim;
      internal FirstEndpoint(bool failClaim) => _failClaim = failClaim;

      public static string Name => "FirstMayThrowWhenClaimed";
      public static EndpointId Id { get; } = new(Guid.Parse("3C1E8A57-6B0D-4F92-A4E3-9D27B5F01C68"));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.OnClaimed((_, _) => _failClaim ? Task.FromException(new IOException(Failure)) : Task.CompletedTask);
   }

   sealed class SecondEndpoint : ExactlyOnceEndpointDeclaration<SecondEndpoint>, IEndpointIdentity
   {
      internal const string Failure = "The second's work when claimed failed: its disk is full.";
      readonly bool _failClaim;
      internal SecondEndpoint(bool failClaim) => _failClaim = failClaim;

      public static string Name => "SecondMayThrowWhenClaimed";
      public static EndpointId Id { get; } = new(Guid.Parse("8E4B2D91-07A6-4C35-B1F8-6A3E90C2D7B4"));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.OnClaimed((_, _) => _failClaim ? Task.FromException(new IOException(Failure)) : Task.CompletedTask);
   }
}
