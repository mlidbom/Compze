using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.ServiceClient._private;

///<summary>The environment variable <see cref="DbPoolServiceRegistry.AddressVariable"/>, which points the pools of a process whose registration<br/>
/// names no DbPool service at one: its machine and port, such as <c>threadripper:7531</c>.</summary>
static class DbPoolServiceAddressVariable
{
   ///<summary>The address the variable names, or null where it isn't set.</summary>
   internal static DbPoolServiceAddress? Value
   {
      get
      {
         if(Environment.GetEnvironmentVariable(DbPoolServiceRegistry.AddressVariable) is not { Length: > 0 } address) return null;
         try
         {
            return DbPoolServiceAddress.Parse(address);
         }
         catch(ArgumentException notAnAddress)
         {
            throw new InvalidOperationException($"{DbPoolServiceRegistry.AddressVariable} is '{address}', which is no address of a DbPool service: write it as host:port, such as threadripper:7531.", notAnAddress);
         }
      }
   }

   ///<summary>The service a pool whose registration names none reserves from: the one the variable names, or else the one on this machine.</summary>
   internal static DbPoolServiceAddress OrTheDefault => Value ?? DbPoolServiceAddress.OnThisMachine;
}
