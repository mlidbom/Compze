using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Testing;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Checks that every specification that exhausts the thread pool (<see cref="ExhaustedThreadPool"/>) is in the<br/>
/// <c>WithAnExhaustedThreadPool</c> namespace under its test assembly's root and that every specification there exhausts the thread pool.<br/>
/// That namespace lists every guard of a synchronous call against a busy thread pool, and the table in README.md is the<br/>
/// checklist of guarded operations. Magnus wants them "findable and auditable without archaeology"<br/>
/// ([Making sync -> async specs findable and auditable.](cloyt:topic?id=352e23b283c74c5db1eddb71e9ad59b5)).</summary>
///<remarks>How: it reads the compiled IL of the test projects. A specification exhausts the pool when its body, or what it calls in the test<br/>
/// projects, lambdas and local functions included, calls <see cref="ExhaustedThreadPool"/>, directly or through<br/>
/// <see cref="ExhaustedThreadPoolBX"/>.</remarks>
public static class ExhaustedThreadPoolNamespacePolicy
{
   const string ExhaustedThreadPoolNamespace = "WithAnExhaustedThreadPool";

   ///<summary>How deep it follows the calls of a specification through the test projects' own methods: a specification calls a helper<br/>
   /// of its class, which exhausts the pool in a lambda, or not at all.</summary>
   const int MaxCallDepth = 6;

   [XF] public static void No_test_project_exhausts_the_thread_pool_outside_its_WithAnExhaustedThreadPool_namespace() =>
      GetTestAssemblyMethods(type => !IsInExhaustedThreadPoolNamespace(type))
        .Where(method => method.GetCalledMethods().Any(IsThreadPoolExhaustingMethod))
        .Select(method => $"{method.GetSourceMemberFullName()} exhausts the thread pool outside {method.DeclaringType!.Assembly.GetName().Name}.{ExhaustedThreadPoolNamespace}")
        .Distinct()
        .Order(StringComparer.Ordinal)
        .Must().SequenceEqual([]);

   [XF] public static void Every_specification_in_a_WithAnExhaustedThreadPool_namespace_exhausts_the_thread_pool()
   {
      var specifications = GetTestAssemblyMethods(IsInExhaustedThreadPoolNamespace).Where(IsSpecification).ToList();
      specifications.Must().NotBeEmpty();
      specifications.Where(specification => !CallsTarget(specification, IsThreadPoolExhaustingMethod))
                    .Select(specification => $"{specification.DeclaringType!.FullName}.{specification.Name} doesn't exhaust the thread pool")
                    .Order(StringComparer.Ordinal)
                    .Must().SequenceEqual([]);
   }

   static bool IsInExhaustedThreadPoolNamespace(Type type) =>
      type.Namespace == $"{type.Assembly.GetName().Name}.{ExhaustedThreadPoolNamespace}";

   static bool IsThreadPoolExhaustingMethod(MethodBase method) => IsThreadPoolExhaustingType(method.DeclaringType);

   ///<summary>Whether <paramref name="type"/> is <see cref="ExhaustedThreadPool"/> or <see cref="ExhaustedThreadPoolBX"/>, or nested in either,<br/>
   /// as its lambdas are.</summary>
   static bool IsThreadPoolExhaustingType(Type? type) => type is not null
                                                                   && (type == typeof(ExhaustedThreadPool)
                                                                    || type == typeof(ExhaustedThreadPoolBX)
                                                                    || IsThreadPoolExhaustingType(type.DeclaringType));

   ///<summary>Whether <paramref name="method"/> is a fact or a theory of xUnit, by an attribute derived from its <c>FactAttribute</c>, which<br/>
   /// the test projects of xUnit 2 and of xUnit 3 each have of their own.</summary>
   static bool IsSpecification(MethodBase method) => method.GetCustomAttributes(inherit: false).Any(attribute => IsXunitFactAttribute(attribute.GetType()));

   static bool IsXunitFactAttribute(Type? type) => type != null && (type.FullName == "Xunit.FactAttribute" || IsXunitFactAttribute(type.BaseType));

   const BindingFlags AllDeclaredMembers = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   ///<summary>Every method and constructor declared by the types of the test projects that <paramref name="isIncluded"/>, but those of<br/>
   /// <see cref="ExhaustedThreadPoolBX"/>.</summary>
   static IEnumerable<MethodBase> GetTestAssemblyMethods(Func<Type, bool> isIncluded)
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      return AppDomain.CurrentDomain.AllCompzeAssemblies()
                      .Where(IsTestAssembly)
                      .SelectMany(assembly => assembly.GetTypes())
                      .Where(type => isIncluded(type) && !IsThreadPoolExhaustingType(type))
                      .SelectMany(type => type.GetMethods(AllDeclaredMembers).Concat<MethodBase>(type.GetConstructors(AllDeclaredMembers)));
   }

   static bool IsTestAssembly(Assembly assembly) => CompzeRepository.IsTestProject(assembly.GetName().Name!);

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
         current = [..called.Where(it => it.DeclaringType is {} declaringType && IsTestAssembly(declaringType.Assembly))];
      }

      return false;
   }
}
