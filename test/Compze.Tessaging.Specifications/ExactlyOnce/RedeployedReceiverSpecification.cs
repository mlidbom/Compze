using System.Threading.Channels;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>A Sender, and a receiver that subscribes to <see cref="NumberedExactlyOnceTevent"/> and is then redeployed without that subscription. It<br/>
/// handles <see cref="NumberedExactlyOnceTommand"/> both before and after.</summary>
public abstract class RedeployedReceiverSpecification : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

   ///<param name="clock">The clock the Sender's container registers: null for the system clock.</param>
   private protected sealed class Sender(TimeProvider? clock = null) : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderWhoseAnswerIsLost";
      public static EndpointId Id { get; } = new(Guid.Parse("4d9c4a1e-6c1f-4d4f-9b51-3f1c0f6a2e71"));

      readonly TimeProvider? _clock = clock;
      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireTessagingSpecificationTypeMappings();
         if(_clock != null) registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      }
   }

   ///<summary>The receiver as each of its deployments declares it: the same endpoint, of the same name and identity.</summary>
   private protected abstract class ReceiverDeclaration<TIdentity> : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      protected static string ReceiverName => "RedeployedReceiver";
      protected static EndpointId ReceiverId { get; } = new(Guid.Parse("b9e0f7a8-2b0c-4a8e-8f35-6a1d2c9e4b13"));

      readonly Channel<int> _commits = Channel.CreateUnbounded<int>();
      internal ChannelReader<int> Commits => _commits.Reader;
      internal Task<int> NextCommitAsync() => Commits.ReadAsync().AsTask().WaitAsync(TestTimeout);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => RecordOnCommit(it.Number));
      protected void RecordOnCommit(int number) => Transaction.Current!.OnCommittedSuccessfully(() => _commits.Writer.TryWrite(number));
   }

   private protected sealed class SubscribedReceiver : ReceiverDeclaration<SubscribedReceiver>, IEndpointIdentity
   {
      public static string Name => ReceiverName;
      public static EndpointId Id => ReceiverId;
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => RecordOnCommit(it.Number));
   }

   private protected sealed class UnsubscribedReceiver : ReceiverDeclaration<UnsubscribedReceiver>, IEndpointIdentity
   {
      public static string Name => ReceiverName;
      public static EndpointId Id => ReceiverId;
   }
}
