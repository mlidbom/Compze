using Compze.DbPool._internal;
using Compze.DbPool.ServiceClient._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.ServiceClient._internal;

///<summary>The <see cref="IDatabaseLenderFactory"/> of the PostgreSQL, MySQL and SQL Server providers: their pools reserve their databases<br/>
/// from the DbPool service their registration names, or else from the one <see cref="DbPoolServiceAddressVariable"/> names.</summary>
sealed class DbPoolServiceLenders : IDatabaseLenderFactory
{
   ///<summary>Registers the lenders of pools on <paramref name="engine"/>. <paramref name="clearDriverPools"/> clears this process's driver<br/>
   /// pools for a connection string the service lent, which a pool does with each one it returns. <paramref name="setUpTheSchema"/> runs the<br/>
   /// statements of a pool's <see cref="DatabaseSchema"/> in the database at a connection string the service lent.</summary>
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar, SqlEngine engine, Action<string> clearDriverPools, Action<string, IReadOnlyList<string>> setUpTheSchema) =>
      registrar.Register(Singleton.For<IDatabaseLenderFactory>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new DbPoolServiceLenders(engine, clearDriverPools, setUpTheSchema)));

   readonly SqlEngine _engine;
   readonly Action<string> _clearDriverPools;
   readonly Action<string, IReadOnlyList<string>> _setUpTheSchema;

   DbPoolServiceLenders(SqlEngine engine, Action<string> clearDriverPools, Action<string, IReadOnlyList<string>> setUpTheSchema)
   {
      _engine = engine;
      _clearDriverPools = clearDriverPools;
      _setUpTheSchema = setUpTheSchema;
   }

   public IDatabaseLender CreateLender(TimeSpan reservationLength, DbPoolServiceAddress? service) =>
      new DbPoolServiceLender(DbPoolServiceConnection.To(service ?? DbPoolServiceAddressVariable.OrTheDefault), _engine, reservationLength, _clearDriverPools, _setUpTheSchema);
}
