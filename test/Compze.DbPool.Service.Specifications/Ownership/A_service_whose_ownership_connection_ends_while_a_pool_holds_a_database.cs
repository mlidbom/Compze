using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.Specifications.Ownership;

///<summary>The service holds its lock on the instance on a connection of its own, its ownership connection. The SQL server ends that connection's<br/>
/// session here, as it would on a restart, a network failure or an administrator's kill. The service may create two databases only.</summary>
public class A_service_whose_ownership_connection_ends_while_a_pool_holds_a_database : DbPoolServiceSpecification
{
   const string Table = "written_before_the_ownership_connection_ended";
   string _held = "", _reservedAfterwards = "";
   SqlSession _endedSession = null!, _sessionHoldingTheLockAfterwards = null!;

   protected override int MaximumNumberOfDatabases => 2;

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

   [PCT] public void a_pool_that_reserves_afterwards_is_given_another_database() =>
      Instance.DatabaseNamed(_reservedAfterwards).Must().NotBe(Instance.DatabaseNamed(_held));

   [PCT] public async Task the_held_database_keeps_what_its_pool_wrote() => (await Instance.HasTableAsync(_held, Table)).Must().BeTrue();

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
