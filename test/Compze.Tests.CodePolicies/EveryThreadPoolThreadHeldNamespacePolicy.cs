using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Checks that every specification that holds every thread-pool thread (<see cref="EveryThreadPoolThreadHeld"/>) is in the<br/>
/// <c>WithEveryThreadPoolThreadHeld</c> namespace under its test assembly's root and that every specification there holds every thread-pool thread.<br/>
/// That namespace lists every guard of a synchronous call against a busy thread pool, and the table in README.md is the<br/>
/// checklist of guarded operations. Magnus wants them "findable and auditable without archaeology"<br/>
/// ([Making sync -> async specs findable and auditable.](cloyt:topic?id=352e23b283c74c5db1eddb71e9ad59b5)).<br/>
/// The namespace includes specifications that hold the pool for other purposes,<br/>
/// such as to prevent a listener from accepting connections.</summary>
///<remarks>How: it reads the compiled IL of the test projects. A specification holds the pool when its body, or what it calls in the test<br/>
/// projects, lambdas and local functions included, calls <see cref="EveryThreadPoolThreadHeld"/>.</remarks>
public static class EveryThreadPoolThreadHeldNamespacePolicy
{
   const string EveryThreadPoolThreadHeldNamespace = "WithEveryThreadPoolThreadHeld";

   ///<summary>How deep it follows the calls of a specification through the test projects' own methods: a specification calls a helper<br/>
   /// of its class, which calls the pool's hold in a lambda, or not at all.</summary>
   const int MaxCallDepth = 6;

   [XF] public static void No_test_project_holds_every_thread_pool_thread_outside_its_WithEveryThreadPoolThreadHeld_namespace() =>
      GetTestAssemblyMethods(type => !IsInEveryThreadPoolThreadHeldNamespace(type))
        .Where(method => method.GetCalledMethods().Any(IsThreadPoolHoldMethod))
        .Select(method => $"{method.GetSourceMemberFullName()} holds every thread-pool thread outside {method.DeclaringType!.Assembly.GetName().Name}.{EveryThreadPoolThreadHeldNamespace}")
        .Distinct()
        .Order(StringComparer.Ordinal)
        .Must().SequenceEqual([]);

   [XF] public static void Every_specification_in_a_WithEveryThreadPoolThreadHeld_namespace_holds_every_thread_pool_thread()
   {
      var specifications = GetTestAssemblyMethods(IsInEveryThreadPoolThreadHeldNamespace).Where(IsSpecification).ToList();
      specifications.Must().NotBeEmpty();
      specifications.Where(specification => !CallsTarget(specification, IsThreadPoolHoldMethod))
                    .Select(specification => $"{specification.DeclaringType!.FullName}.{specification.Name} doesn't hold every thread-pool thread")
                    .Order(StringComparer.Ordinal)
                    .Must().SequenceEqual([]);
   }

   static bool IsInEveryThreadPoolThreadHeldNamespace(Type type) =>
      type.Namespace == $"{type.Assembly.GetName().Name}.{EveryThreadPoolThreadHeldNamespace}";

   static bool IsThreadPoolHoldMethod(MethodBase method) => method.DeclaringType == typeof(EveryThreadPoolThreadHeld);

   ///<summary>Whether <paramref name="method"/> is a fact or a theory of xUnit, by an attribute derived from its <c>FactAttribute</c>, which<br/>
   /// the test projects of xUnit 2 and of xUnit 3 each have of their own.</summary>
   static bool IsSpecification(MethodBase method) => method.GetCustomAttributes(inherit: false).Any(attribute => IsXunitFactAttribute(attribute.GetType()));

   static bool IsXunitFactAttribute(Type? type) => type != null && (type.FullName == "Xunit.FactAttribute" || IsXunitFactAttribute(type.BaseType));

   const BindingFlags AllDeclaredMembers = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   ///<summary>Every method and constructor declared by the types of the test projects that <paramref name="isIncluded"/>, but<br/>
   /// Compze.Tests.Infrastructure's, which declares <see cref="EveryThreadPoolThreadHeld"/>.</summary>
   static IEnumerable<MethodBase> GetTestAssemblyMethods(Func<Type, bool> isIncluded)
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      return AppDomain.CurrentDomain.AllCompzeAssemblies()
                      .Where(CanHoldEveryThreadPoolThread)
                      .SelectMany(assembly => assembly.GetTypes())
                      .Where(isIncluded)
                      .SelectMany(type => type.GetMethods(AllDeclaredMembers).Concat<MethodBase>(type.GetConstructors(AllDeclaredMembers)));
   }

   static bool CanHoldEveryThreadPoolThread(Assembly assembly) =>
      CompzeRepository.IsTestProject(assembly.GetName().Name!) && assembly != typeof(EveryThreadPoolThreadHeld).Assembly;

   ///<summary>Follows calls from <paramref name="method"/> up to <see cref="MaxCallDepth"/> levels deep<br/>
   /// to find a method matching <paramref name="isTarget"/>.</summary>
   static bool CallsTarget(MethodBase method, Func<MethodBase, bool> isTarget)
   {
      var visited = new HashSet<MethodBase>();
      var current = new List<MethodBase> { method };
      for(var depth = 0; depth < MaxCallDepth && current.Count > 0; depth++)
      {
         var called = current.Where(visited.Add).SelectMany(it => it.GetCalledMethods()).ToList();
         if(called.Any(isTarget)) return true;
         current = [..called.Where(it => it.DeclaringType is {} declaringType && CanHoldEveryThreadPoolThread(declaringType.Assembly))];
      }

      return false;
   }
}
