using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Ownership;

///<summary>The service holds its lock on the instance on a connection of its own, its ownership connection. The SQL server ends that connection's<br/>
/// session here, as it would on a restart, a network failure or an administrator's kill. Having taken the lock again, the service knows<br/>
/// nothing of the reservations made before, as after a restart of its own. It may create one database only, so that it can lend no other.</summary>
public class A_service_whose_ownership_connection_ends_while_a_pool_holds_a_database : DbPoolServiceSpecification
{
   const string Table = "written_before_the_ownership_connection_ended";
   string _held = "", _reservedAfterwards = "";
   SqlSession _endedSession = null!, _sessionHoldingTheLockAfterwards = null!;

   protected override int MaximumNumberOfDatabases => 1;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _held = await NewPool().ConnectionStringForAsync("held while the ownership connection ends");
      await Instance.CreateTableAsync(_held, Table);
      _endedSession = await Instance.SessionHoldingTheLockOfAsync(PoolName) ?? throw new InvalidOperationException("No session holds the service's lock.");
      await Instance.EndAsync(_endedSession);
      _sessionHoldingTheLockAfterwards = await SessionHoldingTheLockOnceAnotherHoldsItAsync();
      _reservedAfterwards = await NewPool().ConnectionStringForAsync("reserved after the ownership connection ended");
   }

   [PCT] public void the_service_takes_the_lock_again_on_another_session() => _sessionHoldingTheLockAfterwards.Identity.Must().NotBe(_endedSession.Identity);

   [PCT] public void a_pool_that_reserves_afterwards_is_given_the_held_database() =>
      Instance.DatabaseNamed(_reservedAfterwards).Must().Be(Instance.DatabaseNamed(_held));

   [PCT] public async Task the_held_database_is_emptied_before_it_is_lent_again() =>
      (await Instance.HasTableAsync(_reservedAfterwards, Table)).Must().BeFalse();

   ///<summary>The session holding the lock once one other than the ended one does, or the ended one's if none does within 15 seconds.</summary>
   async Task<SqlSession> SessionHoldingTheLockOnceAnotherHoldsItAsync()
   {
      var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
      while(DateTime.UtcNow < deadline)
      {
         if(await Instance.SessionHoldingTheLockOfAsync(PoolName) is {} session && session.Identity != _endedSession.Identity) return session;
         await Task.Delay(TimeSpan.FromMilliseconds(250));
      }
      return _endedSession;
   }
}
