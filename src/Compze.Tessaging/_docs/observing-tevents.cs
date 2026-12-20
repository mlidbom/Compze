// ReSharper disable All

using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Documentation.DeclaringTessageTypes;
using Compze.UnitOfWork;

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Documentation.ObservingTevents;

static class ObservingTeventsExample
{
   internal static async Task RunAsync()
   {
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      #region composed_observers
      containerBuilder.Registrar.LocalTessagingEngine(engine => engine
         .ObserveTevents(observe => observe
            .ForTevent((IAccountRegistered registered) => Console.WriteLine($"Observed the registration of {registered.Email}"))
            .ForTeventsPerUnitOfWork((IReadOnlyList<IAccountTevent> tevents) => Console.WriteLine($"A unit of work changed accounts {tevents.Count} times"))));
      #endregion

      await using var container = containerBuilder.Build();
      var engine = container.RootResolver.Resolve<ILocalTessagingEngine>();

      using(var accountList = new AccountListView(container.RootResolver.Resolve<IDynamicTeventObservers>()))
      {
         container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            var publisher = unitOfWork.Resolve<IUnitOfWorkTeventPublisher>();
            var accountId = Guid.NewGuid();
            publisher.Publish(new AccountRegistered(accountId, "ada@example.com"));
            publisher.Publish(new AccountEmailChanged(accountId, "ada.lovelace@example.com"));
         });

         #region awaiting_the_observers
         await engine.AwaitNoTessagesInFlightAsync();
         #endregion
      }

      await engine.StopAsync();
   }
}

#region dynamic_observer
class AccountListView : IDisposable
{
   readonly IDisposable _observation;

   public AccountListView(IDynamicTeventObservers observers) =>
      _observation = observers.ObserveTevents(observe => observe.ForTevent((IAccountTevent tevent) => Refresh(tevent)));

   void Refresh(IAccountTevent tevent) => Console.WriteLine($"The account list shows the change to account {tevent.AccountId}");

   public void Dispose() => _observation.Dispose();
}
#endregion

#region ending_a_dynamic_observer_that_publishes
class WelcomeMailer
{
   readonly IDynamicTeventObservation _observation;

   public WelcomeMailer(IDynamicTeventObservers observers, IIndependentTeventPublisher publisher) =>
      _observation = observers.ObserveTevents(observe => observe.ForTevent(async (IAccountRegistered registered) =>
      {
         Console.WriteLine($"Mailing a welcome to {registered.Email}");
         await publisher.PublishAsync(new WelcomeMailed(registered.AccountId));
      }));

   //Called before the engine stops, so that a welcome being mailed publishes WelcomeMailed before the stop begins.
   public Task EndAsync() => _observation.EndAsync();
}
#endregion

public interface IWelcomeMailed : IAccountTevent;

public class WelcomeMailed(Guid accountId) : IWelcomeMailed
{
   public Guid AccountId { get; private set; } = accountId;
}
