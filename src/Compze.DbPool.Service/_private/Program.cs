using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private;

///<summary>The DbPool service's program: <c>compze-dbpool-service run</c> runs the service in the foreground, as its configuration file says,<br/>
/// until it is told to stop (Ctrl+C), and <c>install-windows-service</c> registers it as a Windows service.</summary>
static class Program
{
   const string Usage = """
                        The DbPool service. Its commands:

                          run [--configuration <file>]
                              Runs the service in the foreground until stopped (Ctrl+C), as the configuration file says: by default
                              %ProgramData%\Compze.DbPool.Service\configuration.json. Where the file doesn't exist, it writes one to fill in,
                              and stops.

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
         case ["run"]:
            return await RunAsync(DefaultConfigurationFile).caf();
         case ["run", "--configuration", var configurationFile]:
            return await RunAsync(new FileInfo(configurationFile)).caf();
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

   static async Task<int> RunAsync(FileInfo configurationFile)
   {
      if(!configurationFile.Exists)
      {
         configurationFile.Directory!.Create();
         await File.WriteAllTextAsync(configurationFile.FullName, ConfigurationToFillIn).caf();
         await Console.Error.WriteLineAsync($"There was no configuration at {configurationFile.FullName}. One to fill in is there now: fill it in, and run the service again.").caf();
         return 1;
      }

#pragma warning disable CA2000 // Disposed through what caf() wraps it in, as the awaits of this program are made.
      var service = await DbPoolService.StartAsync(DbPoolServiceConfiguration.FromFile(configurationFile)).caf();
#pragma warning restore CA2000
      await using var _ = service.caf();
      Console.WriteLine($"The DbPool service runs, its registry server listening at {service.RegistryServerListensAt}. Ctrl+C stops it.");
      await Task.WhenAny(ToldToStopAsync(), service.Stopped).caf();
      return 0;
   }

   static Task ToldToStopAsync()
   {
      var toldToStop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      Console.CancelKeyPress += (_, cancelKeyPress) =>
      {
         cancelKeyPress.Cancel = true; //The service stops by returning from Main, which disposes it and releases its locks, not by being terminated here.
         toldToStop.TrySetResult();
      };
      return toldToStop.Task;
   }
}
