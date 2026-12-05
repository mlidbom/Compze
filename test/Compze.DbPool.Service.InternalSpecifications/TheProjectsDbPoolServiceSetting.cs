namespace Compze.DbPool.Service.InternalSpecifications;

///<summary>The DbPool service this process's pools reserve from, as a test project's build property <c>CompzeDbPoolService</c> names it, in its<br/>
/// runtime form: the setting <c>Compze.DbPool.Service</c> of the project's runtimeconfig.json. A specification changes it while it runs, as a<br/>
/// project whose file named its own service would, and puts back what the project set.</summary>
static class TheProjectsDbPoolServiceSetting
{
   const string RuntimeName = "Compze.DbPool.Service";

   static readonly object? AsTheProjectSetsIt = AppContext.GetData(RuntimeName);

   internal static void PointThePoolsAt(string serviceAddress) => AppContext.SetData(RuntimeName, serviceAddress);

   internal static void PutBack() => AppContext.SetData(RuntimeName, AsTheProjectSetsIt);
}
