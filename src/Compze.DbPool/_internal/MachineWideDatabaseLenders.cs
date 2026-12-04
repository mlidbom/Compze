using Compze.DbPool._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool._internal;

///<summary>The <see cref="IDatabaseLenderFactory"/> of pools that share their databases with every pool on this machine, reserved in the<br/>
/// machine-wide state and reset in the pool's own process through the registered <see cref="IDbPoolSqlLayer"/>: the SQLite providers'.</summary>
sealed class MachineWideDatabaseLenders : IDatabaseLenderFactory
{
   ///<summary>Registers the lenders of pools on the <see cref="IDbPoolSqlLayer"/> the registration of a provider registers beside it.</summary>
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IDatabaseLenderFactory>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy((IDbPoolSqlLayer sqlLayer) => new MachineWideDatabaseLenders(sqlLayer)));

   readonly IDbPoolSqlLayer _sqlLayer;

   MachineWideDatabaseLenders(IDbPoolSqlLayer sqlLayer) => _sqlLayer = sqlLayer;

   public IDatabaseLender CreateLender(TimeSpan reservationLength, DbPoolServiceAddress? service) => new MachineWideDatabaseLender(_sqlLayer, reservationLength);
}
