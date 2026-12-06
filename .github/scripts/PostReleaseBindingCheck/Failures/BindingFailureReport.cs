using System.Globalization;
using System.Text;
using PostReleaseBindingCheck.Packages;

namespace PostReleaseBindingCheck.Failures;

/// <summary>
/// What the post-release binding check prints when the <see cref="PostReleasePackageSet"/> does not bind, and whether that fails the release.<br/>
/// It prints the <see cref="BindingFailure"/>s in two sections, each grouped by the pair of packages it is between:<br/>
/// first those that <see cref="BindingFailure.InvolvesThisRelease"/>, which fail it, then those between published packages,<br/>
/// which a release neither causes nor fixes, and which it reports without failing.
/// </summary>
sealed class BindingFailureReport
{
   readonly IReadOnlyList<BindingFailure> _failuresInvolvingThisRelease;
   readonly IReadOnlyList<BindingFailure> _failuresBetweenPublishedPackages;

   public BindingFailureReport(IReadOnlyList<BindingFailure> failures)
   {
      _failuresInvolvingThisRelease = [..failures.Where(failure => failure.InvolvesThisRelease)];
      _failuresBetweenPublishedPackages = [..failures.Where(failure => !failure.InvolvesThisRelease)];
   }

   /// <summary>Whether a failure involves a package of this release: the check then exits with 1, and the release does not publish.</summary>
   public bool FailsTheRelease => _failuresInvolvingThisRelease.Count > 0;

   public override string ToString()
   {
      var report = new StringBuilder();
      report.AppendLine("Post-release binding check: once this release is out, these Compze packages would fail at runtime against each other.");
      AppendSection(report, "Failures that involve a package of this release, which fail it:", _failuresInvolvingThisRelease);
      AppendSection(report, "Failures between published packages, which this release neither causes nor fixes, so they don't fail it:", _failuresBetweenPublishedPackages);
      return report.ToString();
   }

   static void AppendSection(StringBuilder report, string heading, IReadOnlyList<BindingFailure> failures)
   {
      if(failures.Count == 0) return;
      report.AppendLine();
      report.AppendLine(heading);
      foreach(var packagePair in failures.GroupBy(failure => (failure.ReferencingPackage, failure.ReferencedPackage)))
      {
         report.AppendLine();
         report.AppendLine(CultureInfo.InvariantCulture, $"{packagePair.Key.ReferencingPackage} against {packagePair.Key.ReferencedPackage}:");
         foreach(var failure in packagePair) report.AppendLine(CultureInfo.InvariantCulture, $"  {failure.Kind}: {failure.Explanation}");
      }
   }
}
