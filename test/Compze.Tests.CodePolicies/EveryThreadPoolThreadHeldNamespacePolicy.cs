using System.Reflection;
using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Keeps every specification that holds every thread-pool thread (<see cref="EveryThreadPoolThreadHeld"/>) in the one namespace of<br/>
/// its test project for them, the project's root namespace and <c>.WithEveryThreadPoolThreadHeld</c>, and every specification there<br/>
/// holding it. So that namespace lists every guard of a synchronous call against a busy thread pool, and its README's table is the<br/>
/// checklist of what is guarded: Magnus, 2026-12-03, topic 352e23b283c74c5db1eddb71e9ad59b5, wants them "findable and auditable<br/>
/// without archaeology". It also holds the few specifications that hold the pool for another purpose, which its README lists too,<br/>
/// such as to keep a listener from accepting.</summary>
///<remarks>How: it reads the compiled IL of the test projects. A specification holds the pool when its body, or what it calls in the test<br/>
/// projects, lambdas and local functions included, calls <see cref="EveryThreadPoolThreadHeld"/>, or a test project's own copy of it, a<br/>
/// type of the same name: Compze.Sql.InternalSpecifications has one, so as to use nothing of Compze's test infrastructure.</remarks>
public static class EveryThreadPoolThreadHeldNamespacePolicy
{
   const string NamespaceOfThePoolHeldSpecifications = "WithEveryThreadPoolThreadHeld";

   ///<summary>How deep it follows the calls of a specification through the test projects' own methods: a specification calls a helper<br/>
   /// of its class, which calls the pool's hold in a lambda, or not at all.</summary>
   const int CallDepthFollowed = 6;

   [XF] public static void No_test_project_holds_every_thread_pool_thread_outside_its_WithEveryThreadPoolThreadHeld_namespace() =>
      MethodsOfTheTestProjects(type => !IsInTheNamespaceOfThePoolHeldSpecifications(type))
        .Where(method => method.MethodsItsBodyCalls().Any(IsAMemberOfEveryThreadPoolThreadHeld))
        .Select(method => $"{method.TypeAndMemberItWasWrittenIn()} holds every thread-pool thread outside {method.DeclaringType!.Assembly.GetName().Name}.{NamespaceOfThePoolHeldSpecifications}")
        .Distinct()
        .Order(StringComparer.Ordinal)
        .Must().SequenceEqual([]);

   [XF] public static void Every_specification_in_a_WithEveryThreadPoolThreadHeld_namespace_holds_every_thread_pool_thread()
   {
      var specifications = MethodsOfTheTestProjects(IsInTheNamespaceOfThePoolHeldSpecifications).Where(IsASpecification).ToList();
      specifications.Must().NotBeEmpty();
      specifications.Where(specification => !Reaches(specification, IsAMemberOfEveryThreadPoolThreadHeld))
                    .Select(specification => $"{specification.DeclaringType!.FullName}.{specification.Name} doesn't hold every thread-pool thread")
                    .Order(StringComparer.Ordinal)
                    .Must().SequenceEqual([]);
   }

   static bool IsInTheNamespaceOfThePoolHeldSpecifications(Type type) =>
      type.Namespace == $"{type.Assembly.GetName().Name}.{NamespaceOfThePoolHeldSpecifications}";

   static bool IsAMemberOfEveryThreadPoolThreadHeld(MethodBase method) => method.DeclaringType is {} type && IsEveryThreadPoolThreadHeld(type);

   static bool IsEveryThreadPoolThreadHeld(Type type) => type.Name == nameof(EveryThreadPoolThreadHeld);

   ///<summary>Whether <paramref name="type"/> is <see cref="EveryThreadPoolThreadHeld"/>, a copy of it, or a type nested in either, whose methods<br/>
   /// hold the pool for the specifications rather than being specifications themselves.</summary>
   static bool IsPartOfEveryThreadPoolThreadHeld(Type type) => IsEveryThreadPoolThreadHeld(type) || type.DeclaringType is {} declaringType && IsPartOfEveryThreadPoolThreadHeld(declaringType);

   ///<summary>Whether <paramref name="method"/> is a fact or a theory of xUnit, by an attribute derived from its <c>FactAttribute</c>, which<br/>
   /// the test projects of xUnit 2 and of xUnit 3 each have of their own.</summary>
   static bool IsASpecification(MethodBase method) => method.GetCustomAttributes(inherit: false).Any(attribute => IsOrDerivesFromXunitsFactAttribute(attribute.GetType()));

   static bool IsOrDerivesFromXunitsFactAttribute(Type? type) => type != null && (type.FullName == "Xunit.FactAttribute" || IsOrDerivesFromXunitsFactAttribute(type.BaseType));

   const BindingFlags DeclaredByTheType = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

   ///<summary>Every method and constructor declared by the types of the test projects that <paramref name="isIncluded"/>, but<br/>
   /// Compze.Tests.Infrastructure's, which declares <see cref="EveryThreadPoolThreadHeld"/>, and those of a test project's own copy of it.</summary>
   static IEnumerable<MethodBase> MethodsOfTheTestProjects(Func<Type, bool> isIncluded)
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      return AppDomain.CurrentDomain.AllCompzeAssemblies()
                      .Where(IsATestProjectThatMayHoldThePool)
                      .SelectMany(assembly => assembly.GetTypes())
                      .Where(type => !IsPartOfEveryThreadPoolThreadHeld(type))
                      .Where(isIncluded)
                      .SelectMany(type => type.GetMethods(DeclaredByTheType).Concat<MethodBase>(type.GetConstructors(DeclaredByTheType)));
   }

   static bool IsATestProjectThatMayHoldThePool(Assembly assembly) =>
      CompzeRepository.IsTestProject(assembly.GetName().Name!) && assembly != typeof(EveryThreadPoolThreadHeld).Assembly;

   ///<summary>Whether <paramref name="method"/>, or a method of the test projects that it calls, to <see cref="CallDepthFollowed"/> calls<br/>
   /// deep, calls a method that <paramref name="isTheTarget"/>.</summary>
   static bool Reaches(MethodBase method, Func<MethodBase, bool> isTheTarget)
   {
      var visited = new HashSet<MethodBase>();
      var current = new List<MethodBase> { method };
      for(var depth = 0; depth < CallDepthFollowed && current.Count > 0; depth++)
      {
         var called = current.Where(visited.Add).SelectMany(it => it.MethodsItsBodyCalls()).ToList();
         if(called.Any(isTheTarget)) return true;
         current = [..called.Where(it => it.DeclaringType is {} declaringType && IsATestProjectThatMayHoldThePool(declaringType.Assembly))];
      }

      return false;
   }
}
