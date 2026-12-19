using Compze.Contracts;
using Microsoft.Extensions.Configuration;

namespace Compze.Internals.Sql.Common._internal;

static class ConfigurationBX
{
   extension(IConfiguration @this)
   {
      ///<summary>The connection string named <paramref name="name"/> in the application's configuration, <c>ConnectionStrings:<paramref name="name"/></c>,<br/>
      /// which a domain database declared by that name connects with. Throws if the configuration has none.</summary>
      internal string ConnectionStringNamed(string name)
      {
         var connectionString = @this.GetConnectionString(name);
         State.Assert(!string.IsNullOrWhiteSpace(connectionString),
                      $"The configuration has no connection string named \"{name}\", ConnectionStrings:{name}, for the domain database declared by that name.");
         return connectionString;
      }
   }
}
