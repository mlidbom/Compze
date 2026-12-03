using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private;

///<summary>The DbPool service's program: <c>compze-dbpool-service run</c> runs the service in the foreground, as its configuration file says,<br/>
/// until it is told to stop (<see cref="RunCommand"/>), and <c>install-windows-service</c> registers it as a Windows service.</summary>
static class Program
{
   const string Usage = """
                        The DbPool service. Its commands:


                        """ + RunCommand.Usage + """


                          install-windows-service [--configuration <file>]
                              Registers the service as a Windows service that starts with Windows, reading that configuration file
                              each time it starts, and starts it. Run it in an elevated prompt, with the configuration filled in.
                              What it logs goes to service.log beside the configuration file.

                          uninstall-windows-service
                              Stops the Windows service and removes its registration. Its configuration file stays.
                        """;

   static readonly FileInfo DefaultConfigurationFile = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Compze.DbPool.Service", "configuration.json"));

   const string ConfigurationToFillIn = """
                                        {
                                          // The IP address of this machine that the machines whose tests use the service can connect to.
                                          "ListenOn": "127.0.0.1",
                                          // The port of the service's registry server: a test process is configured with this machine's name and this port,
                                          // as COMPOSABLE_DBPOOL_SERVICE=<machine>:<port>, or finds the service on its own machine at 7531 when that isn't set.
                                          "RegistryServerPort": 7531,
                                          // The master connection string of each SQL instance the service owns, a login that may create and drop databases.
                                          // Remove an engine to own no instance of it. The tests connect with these too, so use a host name they can reach.
                                          "PostgreSql": "Host=localhost;Database=postgres;Username=postgres;Password=Development!1;",
                                          "MySql": "Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;",
                                          "MicrosoftSql": "Data Source=localhost;Initial Catalog=master;User Id=sa;Password=Development!1;TrustServerCertificate=True;"
                                        }
                                        """;

   public static async Task<int> Main(string[] args)
   {
      switch(args)
      {
         case ["run", .. var options] when RunCommand.Parse(options, DefaultConfigurationFile) is {} run:
            return await run.RunAsync(ConfigurationToFillIn).caf();
         case ["install-windows-service"]:
            return await AsAWindowsService.InstallAsync(DefaultConfigurationFile).caf();
         case ["install-windows-service", "--configuration", var configurationFile]:
            return await AsAWindowsService.InstallAsync(new FileInfo(configurationFile)).caf();
         case ["uninstall-windows-service"]:
            return await AsAWindowsService.UninstallAsync().caf();
         case ["windows-service", "--configuration", var configurationFile]:
            return await AsAWindowsService.RunAsync(new FileInfo(configurationFile)).caf();
         default:
            await Console.Error.WriteLineAsync(Usage).caf();
            return 1;
      }
   }
}
