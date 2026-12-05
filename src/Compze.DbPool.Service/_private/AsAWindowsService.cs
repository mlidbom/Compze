using System.Diagnostics;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool._internal.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Compze.DbPool.Service._private;

///<summary>The DbPool service as a Windows service: registered with the Service Control Manager, which starts it with Windows and runs it<br/>
/// as <see cref="RunAsync"/>, with its configuration file named in the registration.</summary>
static class AsAWindowsService
{
   static string ServiceName => InstalledDbPoolService.Name;

   ///<summary>Registers the service with the Service Control Manager to start with Windows, as LocalSystem, and starts it. Takes an elevated<br/>
   /// prompt. The configuration file must exist: the service reads it each time it starts.</summary>
   internal static async Task<int> InstallAsync(FileInfo configurationFile)
   {
      if(!configurationFile.Exists)
      {
         await Console.Error.WriteLineAsync($"There is no configuration at {configurationFile.FullName}: run the service in the foreground once, which writes one to fill in, fill it in, and install it again.").caf();
         return 1;
      }

      var program = Environment.ProcessPath ?? throw new InvalidOperationException("This process has no path to install the Windows service with.");
      return await ServiceControlAsync("create", ServiceName, "binPath=", $"\"{program}\" windows-service --configuration \"{configurationFile.FullName}\"", "start=", "delayed-auto", "DisplayName=", "Compze DbPool service").caf() is var created and not 0
                ? created
                : await ServiceControlAsync("start", ServiceName).caf();
   }

   ///<summary>Stops the service and removes its registration. Its configuration file stays, as do the reservations in the SQL instances' tables.</summary>
   internal static async Task<int> UninstallAsync()
   {
      await ServiceControlAsync("stop", ServiceName).caf();
      return await ServiceControlAsync("delete", ServiceName).caf();
   }

   ///<summary>What the Service Control Manager runs: the service, until Windows stops it. What it logs goes to <c>service.log</c> beside its<br/>
   /// configuration file.</summary>
   internal static async Task<int> RunAsync(FileInfo configurationFile)
   {
      using var log = new StreamWriter(Path.Combine(configurationFile.DirectoryName!, "service.log"), append: true) { AutoFlush = true };
      Console.SetOut(log);
      Console.SetError(log);
      var builder = Host.CreateApplicationBuilder();
      builder.Services.AddWindowsService(options => options.ServiceName = ServiceName);
      builder.Services.AddHostedService(_ => new TheDbPoolServiceRunning(configurationFile));
      using var host = builder.Build();
      await host.RunAsync().caf();
      return 0;
   }

   static async Task<int> ServiceControlAsync(params string[] arguments)
   {
      var startInfo = new ProcessStartInfo("sc.exe") { UseShellExecute = false };
      foreach(var argument in arguments) startInfo.ArgumentList.Add(argument);
      using var serviceControl = Process.Start(startInfo) ?? throw new InvalidOperationException("sc.exe didn't start.");
      await serviceControl.WaitForExitAsync().caf();
      return serviceControl.ExitCode;
   }

   ///<summary>The DbPool service, for as long as the Windows service runs.</summary>
   sealed class TheDbPoolServiceRunning : BackgroundService
   {
      readonly FileInfo _configurationFile;

      internal TheDbPoolServiceRunning(FileInfo configurationFile) => _configurationFile = configurationFile;

      protected override async Task ExecuteAsync(CancellationToken stoppingToken)
      {
#pragma warning disable CA2000 // Disposed through what caf() wraps it in, as the awaits of this program are made.
         var service = await DbPoolService.StartAsync(DbPoolServiceConfiguration.FromFile(_configurationFile, DbPoolServiceConfiguration.DefaultPoolName)).caf();
#pragma warning restore CA2000
         await using var _ = service.caf();
         Console.WriteLine($"The DbPool service runs at {service.Address}.");
         await Task.WhenAny(service.Stopped, Task.Delay(Timeout.Infinite, stoppingToken)).caf();
      }
   }
}
