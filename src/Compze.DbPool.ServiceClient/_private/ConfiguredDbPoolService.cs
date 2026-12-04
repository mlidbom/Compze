using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.ServiceClient._private;

///<summary>The DbPool service the pools of this process reserve from, and where that choice comes from, for a message to name. The test<br/>
/// project's build property <see cref="ProjectSetting"/> names it first, then the environment variable<br/>
/// <see cref="DbPoolServiceRegistry.AddressVariable"/>, and else it is the one on this machine.</summary>
sealed class ConfiguredDbPoolService
{
   ///<summary>The build property that names a project's DbPool service, such as <c>&lt;CompzeDbPoolService&gt;threadripper:7531&lt;/CompzeDbPoolService&gt;</c>.<br/>
   /// The build file Compze.DbPool.ServiceClient's package brings puts it in the project's runtimeconfig.json, as<br/>
   /// <see cref="RuntimeConfigurationName"/>.</summary>
   internal const string ProjectSetting = "CompzeDbPoolService";

   ///<summary>The name the project's setting goes by in its runtimeconfig.json, where <see cref="AppContext.GetData"/> reads it.</summary>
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
      NamedBy(AppContext.GetData(RuntimeConfigurationName) as string, $"which the project's setting {ProjectSetting} names")
      ?? NamedBy(Environment.GetEnvironmentVariable(DbPoolServiceRegistry.AddressVariable), $"which {DbPoolServiceRegistry.AddressVariable} names")
      ?? new ConfiguredDbPoolService(DbPoolServiceAddress.OnThisMachine,
                                     $"this machine's default, as neither the project's setting {ProjectSetting} nor {DbPoolServiceRegistry.AddressVariable} names one");

   static ConfiguredDbPoolService? NamedBy(string? setting, string whereItComesFrom)
   {
      if(setting is not { Length: > 0 }) return null;
      try
      {
         return new ConfiguredDbPoolService(DbPoolServiceAddress.Parse(setting), whereItComesFrom);
      }
      catch(ArgumentException notAnAddress)
      {
         throw new InvalidOperationException($"'{setting}', {whereItComesFrom}, is no address of a DbPool service: write it as host:port, such as threadripper:7531.", notAnAddress);
      }
   }
}
