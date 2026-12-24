using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Internals.TransactionsBX;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>The outbox stores one row for each receiver of a tessage, and a numbering round has a limit to the rows it numbers. Two<br/>
/// tessages are committed, the first and then the second, each to the same two receivers: four rows.</summary>
///<remarks>Specified through the outbox's storage, since nothing public controls what commits between two rounds.</remarks>
public abstract class When_a_numbering_round_reaches_its_limit : UniversalTestBase
{
   static readonly EndpointId OneReceiver = new(Guid.Parse("0d5f6a52-3f0c-4a0e-9c2b-6a1f1c8f7e01"));
   static readonly EndpointId OtherReceiver = new(Guid.Parse("a4c9b1e7-58d2-4f63-8a17-2e9d40b7c502"));

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly Outbox.ITessageStorage _storage;
   readonly Dictionary<TessageId, string> _names = [];

   protected When_a_numbering_round_reaches_its_limit() =>
      _storage = _host.RegisterEndpoint(new Sender()).ServiceLocator.Resolve<Outbox.ITessageStorage>();

   protected override async Task InitializeAsyncInternal() => await _storage.StartAsync();
   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   async Task CommitFirstAndSecondAsync()
   {
      await SaveAsync("first");
      await SaveAsync("second");
   }

   Task SaveAsync(string name)
   {
      var tommand = new OrderedTommand();
      _names.Add(tommand.Id, name);
      return TransactionScopeBX.ExecuteAsync(() => _storage.SaveTessageAsync(_storage.CreateWireRepresentation(tommand, tommand.Id), [OneReceiver, OtherReceiver]));
   }

   Task<Outbox.NumberingRoundResult> RunRoundAsync(int limit) => _storage.NumberCommittedTessagesAsync(limit, CancellationToken.None);

   ///<summary>What <paramref name="rounds"/> numbered for <paramref name="receiver"/>, in the order of the numbers: the order it is delivered in.</summary>
   IReadOnlyList<string> GetNumbered(EndpointId receiver, params IReadOnlyList<Outbox.NumberingRoundResult> rounds) =>
      [..rounds.SelectMany(it => it.NumberedTessages).Where(it => it.ReceiverId == receiver).OrderBy(it => it.Tessage.DeliveryStreamSequenceNumber).Select(it => _names[it.Tessage.TessageId])];

   public class between_the_rows_of_the_second_tessage : When_a_numbering_round_reaches_its_limit
   {
      Outbox.NumberingRoundResult _round = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await CommitFirstAndSecondAsync();
         _round = await RunRoundAsync(limit: 3);
      }

      [PCT] public void it_numbers_the_first_alone_for_one_receiver() => GetNumbered(OneReceiver, _round).Must().SequenceEqual(["first"]);
      [PCT] public void it_numbers_the_first_alone_for_the_other_receiver() => GetNumbered(OtherReceiver, _round).Must().SequenceEqual(["first"]);
      [PCT] public void it_says_that_tessages_remain() => _round.HasUnnumberedTessages.Must().BeTrue();

      public class and_the_next_round_runs : between_the_rows_of_the_second_tessage
      {
         Outbox.NumberingRoundResult _nextRound = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _nextRound = await RunRoundAsync(limit: 3);
         }

         [PCT] public void that_round_numbers_the_second_for_one_receiver() => GetNumbered(OneReceiver, _nextRound).Must().SequenceEqual(["second"]);
         [PCT] public void that_round_numbers_the_second_for_the_other_receiver() => GetNumbered(OtherReceiver, _nextRound).Must().SequenceEqual(["second"]);
         [PCT] public void that_round_says_that_none_remain() => _nextRound.HasUnnumberedTessages.Must().BeFalse();
      }
   }

   public class between_the_first_tessage_and_the_second : When_a_numbering_round_reaches_its_limit
   {
      Outbox.NumberingRoundResult _round = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await CommitFirstAndSecondAsync();
         _round = await RunRoundAsync(limit: 2);
      }

      [PCT] public void it_numbers_the_first_for_one_receiver() => GetNumbered(OneReceiver, _round).Must().SequenceEqual(["first"]);
      [PCT] public void it_numbers_the_first_for_the_other_receiver() => GetNumbered(OtherReceiver, _round).Must().SequenceEqual(["first"]);
      [PCT] public void it_says_that_tessages_remain() => _round.HasUnnumberedTessages.Must().BeTrue();
   }

   ///<summary>The first tessage alone has more receivers than the round has rows.</summary>
   public class between_the_rows_of_the_first_tessage : When_a_numbering_round_reaches_its_limit
   {
      Outbox.NumberingRoundResult _round = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await CommitFirstAndSecondAsync();
         _round = await RunRoundAsync(limit: 1);
      }

      [PCT] public void it_numbers_the_first_for_one_receiver_all_the_same() => GetNumbered(OneReceiver, _round).Must().SequenceEqual(["first"]);
      [PCT] public void it_numbers_the_first_for_the_other_receiver_all_the_same() => GetNumbered(OtherReceiver, _round).Must().SequenceEqual(["first"]);
      [PCT] public void it_says_that_tessages_remain() => _round.HasUnnumberedTessages.Must().BeTrue();
   }

   public class between_the_rows_of_the_second_tessage_while_a_tessage_written_before_both_has_yet_to_commit : When_a_numbering_round_reaches_its_limit
   {
      readonly List<Outbox.NumberingRoundResult> _rounds = [];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Task<Outbox.NumberingRoundResult> firstRound = null!;
         await TransactionScopeBX.ExecuteAsync(async () =>
         {
            await SaveAsync("written before both");
            await TransactionScopeBX.SuppressAmbientAsync(async () =>
            {
               await CommitFirstAndSecondAsync();
               firstRound = RunRoundAsync(limit: 3);
               if(TestEnv.SqlLayer != SqlLayer.MsSql) await firstRound; //On SQL Server a round waits for the rows that this transaction has yet to commit.
            });
         });
         _rounds.Add(await firstRound);
         do _rounds.Add(await RunRoundAsync(limit: 3));
         while(_rounds[^1].HasUnnumberedTessages);
      }

      [PCT] public void the_rounds_number_all_three_for_one_receiver() => GetNumbered(OneReceiver, _rounds).Count.Must().Be(3);
      [PCT] public void the_other_receiver_gets_them_in_the_same_order() => GetNumbered(OtherReceiver, _rounds).Must().SequenceEqual(GetNumbered(OneReceiver, _rounds));
   }

   class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "NumberingRoundLimitSender";
      public static EndpointId Id { get; } = new(Guid.Parse("5b7f0c3d-91ae-4d26-b3f8-c04e6a7d1932"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }
}
