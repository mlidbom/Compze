using Compze.Must;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;

namespace Compze.Threading.Specifications.IShared_.IProcessShared_;

public class IProcessShared_specification
{
   readonly string _name = Guid.NewGuid().ToString();

   IProcessShared<object> Open() => MutexScopeMatrixAttribute.Current switch
   {
      MutexScope.Global => IProcessShared.Global(_name, new object()),
      MutexScope.Local  => IProcessShared.Local(_name, new object()),
      _                 => throw new ArgumentOutOfRangeException()
   };

   [MutexScopeMatrix] public void Mutex_IsGlobal_matches_the_scope_used_at_creation()
   {
      using var shared = Open();
      shared.Mutex.IsGlobal.Must().Be(MutexScopeMatrixAttribute.Current == MutexScope.Global);
   }

   [MutexScopeMatrix] public void Mutex_Name_is_the_supplied_name_prefixed_with_its_scope()
   {
      using var shared = Open();
      shared.Mutex.Name.Must().Be($@"{MutexScopeMatrixAttribute.Current}\{_name}");
   }

   [MutexScopeMatrix] public void Mutex_is_the_CriticalSection_used_for_locking()
   {
      using var shared = Open();
      shared.CriticalSection.Must().ReferenceEqual(shared.Mutex);
   }
}
