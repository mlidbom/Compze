using System.Runtime.CompilerServices;

namespace Compze.Internals.Logging.Specifications;

///<summary>
/// The <see cref="CompzeLogger.Backend"/> this process started with: the one a host that never chooses a backend logs to.
/// It is remembered before any specification here runs, since most of them assign another.
///</summary>
static class TheBackendTheProcessStartedWith
{
   internal static ILogBackend Backend { get; private set; } = null!;

   [ModuleInitializer] internal static void Remember() => Backend = CompzeLogger.Backend;
}
