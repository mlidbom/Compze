using Compze.Tests.Infrastructure.XUnit.Logging;
using System.Runtime.CompilerServices;

namespace Compze.Tests.Infrastructure.XUnit;

public static class XUnitInfrastructureModuleInitializer
{
#pragma warning disable CA2255 // This local test library sets up logging for each test process before its first use of the infrastructure.
   [ModuleInitializer]
#pragma warning restore CA2255
   public static void Initialize()
   {
      TestFixtureHelper.SetupSerilog(new XUnitTestSerilogEnricher(), new XUnitTestOutputHelperSink());
   }
}
