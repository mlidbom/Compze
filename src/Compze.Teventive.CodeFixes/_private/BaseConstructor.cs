namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// A constructor of the class an added tevent class derives from, as the added class calls it: its parameters, each as the added class's<br/>
/// constructor takes it on, and whether it takes the taggregate's id, as a created tevent's does.
/// </summary>
sealed class BaseConstructor
{
   internal IReadOnlyList<ConstructorParameter> Parameters { get; }
   internal bool HasTaggregateIdParameter { get; }

   internal BaseConstructor(IReadOnlyList<ConstructorParameter> parameters, bool hasTaggregateIdParameter)
   {
      Parameters = parameters;
      HasTaggregateIdParameter = hasTaggregateIdParameter;
   }

   /// <summary>
   /// The constructor an added class calls, of <paramref name="constructors"/>: for a created tevent, the one that takes the taggregate's<br/>
   /// id, where there is one; otherwise the one that takes nothing; otherwise the one that takes the fewest arguments.
   /// </summary>
   internal static BaseConstructor? FindPreferredConstructor(IReadOnlyList<BaseConstructor> constructors, bool isCreationTevent) =>
      (isCreationTevent ? constructors.FirstOrDefault(it => it.HasTaggregateIdParameter) : null)
   ?? constructors.FirstOrDefault(it => it.Parameters.Count == 0)
   ?? constructors.OrderBy(it => it.Parameters.Count).FirstOrDefault();
}
