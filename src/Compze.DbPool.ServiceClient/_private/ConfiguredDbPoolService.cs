using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.ServiceClient._private;

///<summary>The DbPool service the pools of this process reserve from, and where that choice comes from, for a message to name: the one the<br/>
/// test project's build property <see cref="DbPoolServiceRegistry.ProjectSetting"/> names, else the one on this machine.</summary>
sealed class ConfiguredDbPoolService
{
   ///<summary>The name the project's setting goes by in its runtimeconfig.json, where <see cref="AppContext.GetData"/> reads it: the build file<br/>
   /// Compze.DbPool.ServiceClient's package brings puts it there.</summary>
   const string RuntimeConfigurationName = "Compze.DbPool.Service";

   ConfiguredDbPoolService(DbPoolServiceAddress address, string whereItComesFrom)
   {
      Address = address;
      WhereItComesFrom = whereItComesFrom;
   }

   internal DbPoolServiceAddress Address { get; }

   ///<summary>Where <see cref="Address"/> comes from, as a message names it right after the address, such as <c>which the project's setting<br/>
   /// CompzeDbPoolService names</c>.</summary>
   internal string WhereItComesFrom { get; }

   ///<summary>The service the pools of this process reserve from now. Throws when the setting that names it names no address.</summary>
   internal static ConfiguredDbPoolService OfThisProcess =>
      NamedBy(AppContext.GetData(RuntimeConfigurationName) as string, $"which the project's setting {DbPoolServiceRegistry.ProjectSetting} names")
      ?? new ConfiguredDbPoolService(DbPoolServiceAddress.OnThisMachine, $"this machine's default, as the project's setting {DbPoolServiceRegistry.ProjectSetting} names none");

   static ConfiguredDbPoolService? NamedBy(string? setting, string whereItComesFrom)
   {
      if(setting is not { Length: > 0 }) return null;
      try
      {
         return new ConfiguredDbPoolService(DbPoolServiceAddress.Parse(setting), whereItComesFrom);
      }
      catch(ArgumentException notAnAddress)
      {
         throw new InvalidOperationException($"'{setting}', {whereItComesFrom}, is no address of a DbPool service: write it as host:port, such as 192.168.0.11:7531.", notAnAddress);
      }
   }
}
