using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.IShared_.IProcessShared_;

[Collection(nameof(NonParallelCollection))]
public class IProcessShared_specification : UniversalTestBase
{
   public class Global : IProcessShared_specification
   {
      [XF] public void Mutex_IsGlobal_is_true()
      {
         var shared = IProcessShared.Global("IProcessShared_specification.Global.Mutex_IsGlobal", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.IsGlobal.Must().BeTrue();
      }

      [XF] public void Mutex_Name_is_prefixed_with_Global()
      {
         var shared = IProcessShared.Global("IProcessShared_specification.Global.Mutex_Name", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.Name.Must().Be(@"Global\IProcessShared_specification.Global.Mutex_Name");
      }

      [XF] public void Mutex_LockTimeout_matches_specified_timeout()
      {
         var shared = IProcessShared.Global("IProcessShared_specification.Global.Mutex_LockTimeout", new object(), timeout: LockTimeout.Seconds(7), onAbandonedMutex: null);
         shared.Mutex.LockTimeout.Must().Be(LockTimeout.Seconds(7));
      }
   }

   public class Local : IProcessShared_specification
   {
      [XF] public void Mutex_IsGlobal_is_false()
      {
         var shared = IProcessShared.Local("IProcessShared_specification.Local.Mutex_IsGlobal", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.IsGlobal.Must().BeFalse();
      }

      [XF] public void Mutex_Name_is_prefixed_with_Local()
      {
         var shared = IProcessShared.Local("IProcessShared_specification.Local.Mutex_Name", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.Name.Must().Be(@"Local\IProcessShared_specification.Local.Mutex_Name");
      }

      [XF] public void Mutex_LockTimeout_matches_specified_timeout()
      {
         var shared = IProcessShared.Local("IProcessShared_specification.Local.Mutex_LockTimeout", new object(), timeout: LockTimeout.Seconds(7), onAbandonedMutex: null);
         shared.Mutex.LockTimeout.Must().Be(LockTimeout.Seconds(7));
      }
   }
}
