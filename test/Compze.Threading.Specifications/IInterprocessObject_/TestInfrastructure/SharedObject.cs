using JetBrains.Annotations;

namespace Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

[UsedImplicitly] public class SharedObject
{
   // ReSharper disable once MemberCanBeInternal
   public string Name { get; set; } = "Default";
}
