using Compze.DbPool._internal;
using Compze.DbPool.ServiceClient._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.ServiceClient._internal;

///<summary>The <see cref="IDatabaseLenderFactory"/> of the PostgreSQL, MySQL and SQL Server providers: their pools reserve their databases<br/>
/// from the DbPool service their registration names, or else from the one <see cref="DbPoolServiceAddressVariable"/> names.</summary>
sealed class DbPoolServiceLenders : IDatabaseLenderFactory
{
   ///<summary>Registers the lenders of pools on <paramref name="engine"/>.</summary>
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar, SqlEngine engine) =>
      registrar.Register(Singleton.For<IDatabaseLenderFactory>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new DbPoolServiceLenders(engine)));

   readonly SqlEngine _engine;

   DbPoolServiceLenders(SqlEngine engine) => _engine = engine;

   public IDatabaseLender CreateLender(TimeSpan reservationLength, DbPoolServiceAddress? service) =>
      new DbPoolServiceLender(DbPoolServiceConnection.To(service ?? DbPoolServiceAddressVariable.OrTheDefault), _engine, reservationLength);
}
