using System.Diagnostics;

namespace Compze.DbPool._private;

///<summary>Tells of a <see cref="IDbPool"/> that was never disposed. Each pool holds one, and disposes it as it is disposed. One that the<br/>
/// garbage collector finalizes undisposed belonged to a pool that was dropped undisposed: its databases stay reserved until its<br/>
/// reservations end, and no other pool can reserve them meanwhile.</summary>
///<remarks>It says so on standard error. In a process whose AppContext switch <see cref="FailFastSwitch"/> is on, as DbPool's own test<br/>
/// projects turn it on, it ends the process instead, through <see cref="Environment.FailFast(string)"/>, saying where the pool was created:<br/>
/// a test run then fails on a pool that a test left undisposed.</remarks>
sealed class NeverDisposedPoolDetector : IDisposable
{
   ///<summary>The AppContext switch that makes a pool never disposed end the process. A test project turns it on in its project file:<br/>
   /// <c>&lt;RuntimeHostConfigurationOption Include="Compze.DbPool.FailFastOnAPoolNeverDisposed" Value="true" /&gt;</c>.</summary>
   internal const string FailFastSwitch = "Compze.DbPool.FailFastOnAPoolNeverDisposed";

   readonly bool _failFast;

   ///<summary>Where the pool was created, which costs a stack trace for each pool: so only when <see cref="_failFast"/>.</summary>
   readonly string? _whereThePoolWasCreated;

   internal NeverDisposedPoolDetector()
   {
      _failFast = AppContext.TryGetSwitch(FailFastSwitch, out var isOn) && isOn;
      if(_failFast) _whereThePoolWasCreated = new StackTrace(skipFrames: 1).ToString();
   }

   public void Dispose() => GC.SuppressFinalize(this);

   ~NeverDisposedPoolDetector()
   {
      if(_failFast)
         Environment.FailFast($"""
                               Compze.DbPool: a pool was never disposed, so its databases stay reserved until its reservations end. The AppContext switch {FailFastSwitch} ends the process for it. The pool was created at:
                               {_whereThePoolWasCreated}
                               """);
      else
         Console.Error.WriteLine($"Compze.DbPool: a pool was never disposed, so its databases stay reserved until its reservations end. Turn on the AppContext switch {FailFastSwitch} to have the process end here instead, saying where the pool was created.");
   }
}
