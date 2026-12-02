using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Tests.Reservations;

public class When_SqlClient_begins_a_database_reservations_first_command : DbPoolTestBase
{
   [PCT] public void cancelling_the_reservation_reaches_the_caller_with_its_token()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      using var cancellation = new CancellationTokenSource();
      Invoking(() => CancelSqlClientCommandAtBeginExecute.During(cancellation, token => Pool.ConnectionStringFor("cancel before sending", token)))
        .Must().Throw<OperationCanceledException>().Which.CancellationToken.Must().Be(cancellation.Token);
   }
}
