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
         using var shared = IProcessShared.Global("IProcessShared_specification.Global.Mutex_IsGlobal", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.IsGlobal.Must().BeTrue();
      }

      [XF] public void Mutex_is_the_CriticalSection_used_for_locking()
      {
         using var shared = IProcessShared.Global(Guid.NewGuid().ToString(), new object());
         shared.CriticalSection.Must().Be(shared.Mutex);
      }

      [XF] public void Mutex_Name_is_prefixed_with_Global()
      {
         using var shared = IProcessShared.Global("IProcessShared_specification.Global.Mutex_Name", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.Name.Must().Be(@"Global\IProcessShared_specification.Global.Mutex_Name");
      }
   }

   public class Local : IProcessShared_specification
   {
      [XF] public void Mutex_IsGlobal_is_false()
      {
         using var shared = IProcessShared.Local("IProcessShared_specification.Local.Mutex_IsGlobal", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.IsGlobal.Must().BeFalse();
      }

      [XF] public void Mutex_is_the_CriticalSection_used_for_locking()
      {
         using var shared = IProcessShared.Local(Guid.NewGuid().ToString(), new object());
         shared.CriticalSection.Must().Be(shared.Mutex);
      }

      [XF] public void Mutex_Name_is_prefixed_with_Local()
      {
         using var shared = IProcessShared.Local("IProcessShared_specification.Local.Mutex_Name", new object(), timeout: null, onAbandonedMutex: null);
         shared.Mutex.Name.Must().Be(@"Local\IProcessShared_specification.Local.Mutex_Name");
      }
   }
}
