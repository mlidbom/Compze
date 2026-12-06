using PostReleaseBindingCheck.Packages;

namespace PostReleaseBindingCheck.Failures;

/// <summary>
/// A reason one package of the <see cref="PostReleasePackageSet"/> would fail at runtime against another package of it,<br/>
/// such as a method it calls that the other package no longer has.
/// </summary>
public sealed class BindingFailure
{
   internal BindingFailure(Package referencingPackage, Package referencedPackage, BindingFailureKind kind, string explanation)
   {
      ReferencingPackage = referencingPackage;
      ReferencedPackage = referencedPackage;
      Kind = kind;
      Explanation = explanation;
   }

   /// <summary>The package that would fail: the one whose code uses the <see cref="ReferencedPackage"/>.</summary>
   public Package ReferencingPackage { get; }

   /// <summary>The package whose types or members the <see cref="ReferencingPackage"/> uses.</summary>
   public Package ReferencedPackage { get; }

   public BindingFailureKind Kind { get; }

   /// <summary>What fails, naming the type or member: <c>System.Void Compze.Logging.CompzeLogger::set_LoggerFactoryMethod(...) is missing</c>.</summary>
   public string Explanation { get; }

   /// <summary>
   /// Whether either package is one the release publishes, <see cref="PackageOrigin.ThisRelease"/>: a failure the release causes,<br/>
   /// or one it could fix by publishing the other package too. A failure between two <see cref="PackageOrigin.Published"/> packages<br/>
   /// is there before the release and after it, whatever the release publishes.
   /// </summary>
   internal bool InvolvesThisRelease => ReferencingPackage.Origin == PackageOrigin.ThisRelease || ReferencedPackage.Origin == PackageOrigin.ThisRelease;

   public override string ToString() => $"{ReferencingPackage} against {ReferencedPackage}: {Explanation}";
}
