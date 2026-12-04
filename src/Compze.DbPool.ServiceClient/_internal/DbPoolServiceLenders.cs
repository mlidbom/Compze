using Compze.DbPool._internal;
using Compze.DbPool.ServiceClient._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.ServiceClient._internal;

///<summary>The <see cref="IDatabaseLenderFactory"/> of the PostgreSQL, MySQL and SQL Server providers: their pools reserve their databases<br/>
/// from the DbPool service their registration names, or else from the one <see cref="DbPoolServiceAddressVariable"/> names.</summary>
sealed class DbPoolServiceLenders : IDatabaseLenderFactory
{
   ///<summary>Registers the lenders of pools on <paramref name="engine"/>, which hand a test the connection string<br/>
   /// <paramref name="borrowersConnectionString"/> makes of the one the service lent: with the settings of the driver's pool that bound how<br/>
   /// many idle connections the process keeps, since a pool returning a database closes none of the process's connections to it.</summary>
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar, SqlEngine engine, Func<string, string> borrowersConnectionString) =>
      registrar.Register(Singleton.For<IDatabaseLenderFactory>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new DbPoolServiceLenders(engine, borrowersConnectionString)));

   readonly SqlEngine _engine;
   readonly Func<string, string> _borrowersConnectionString;

   DbPoolServiceLenders(SqlEngine engine, Func<string, string> borrowersConnectionString)
   {
      _engine = engine;
      _borrowersConnectionString = borrowersConnectionString;
   }

   public IDatabaseLender CreateLender(TimeSpan reservationLength, DbPoolServiceAddress? service) =>
      new DbPoolServiceLender(DbPoolServiceConnection.To(service ?? DbPoolServiceAddressVariable.OrTheDefault), _engine, reservationLength, _borrowersConnectionString);
}
