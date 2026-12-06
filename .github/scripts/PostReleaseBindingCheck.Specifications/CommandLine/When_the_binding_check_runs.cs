// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using PostReleaseBindingCheck.Specifications.Fixtures;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace PostReleaseBindingCheck.Specifications.CommandLine;

/// <summary>
/// The program run from its command line, as the release workflows run it: which failures fail the release, by its exit code,<br/>
/// and what it prints of them.
/// </summary>
public class When_the_binding_check_runs : PostReleaseBindingCheckSpecification
{
   const string PackageOfThisReleaseId = "PackageOfThisRelease";
   const string LibraryWithGreet = """public class Greeter { public string Greet() => "hello"; }""";
   const string PackageCallingGreet = "public static class Usage { public static string Use() => new Greeter().Greet(); }";

   public class and_the_packages_bind : When_the_binding_check_runs
   {
      readonly BindingCheckRun _run;

      public and_the_packages_bind()
      {
         var publishedLibrary = Packages.Pack(LibraryId, "1.0.0", LibraryWithGreet);
         var packageOfThisRelease = Packages.Pack(PackageOfThisReleaseId, "1.0.0", PackageCallingGreet, publishedLibrary);
         _run = BindingCheckRun.Of(thisRelease: [packageOfThisRelease], published: [publishedLibrary]);
      }

      [XF] public void it_exits_with_0() => _run.ExitCode.Must().Be(0);
      [XF] public void it_prints_nothing() => _run.PrintedLines.Must().BeEmpty();
   }

   /// <summary>
   /// Library 2.0.0, published, lacks the method that ReleasedPackage 1.0.0, published, calls: a failure between published packages,<br/>
   /// which the release leaves as it is.
   /// </summary>
   public class and_the_only_failure_is_between_published_packages : When_the_binding_check_runs
   {
      readonly BindingCheckRun _run;

      public and_the_only_failure_is_between_published_packages()
      {
         var libraryTheReleasedPackageWasCompiledAgainst = Packages.Pack(LibraryId, "1.0.0", LibraryWithGreet);
         var releasedPackage = Packages.Pack(ReleasedPackageId, "1.0.0", PackageCallingGreet, libraryTheReleasedPackageWasCompiledAgainst);
         var newestPublishedLibrary = Packages.Pack(LibraryId, "2.0.0", "public class Greeter { }");
         var packageOfThisRelease = Packages.Pack(PackageOfThisReleaseId, "1.0.0", "public class Unrelated { }");
         _run = BindingCheckRun.Of(thisRelease: [packageOfThisRelease], published: [releasedPackage, newestPublishedLibrary]);
      }

      [XF] public void it_exits_with_0_so_the_release_passes_the_check() => _run.ExitCode.Must().Be(0);

      [XF] public void it_prints_the_failure_in_the_section_of_failures_between_published_packages_alone() =>
         _run.PrintedLines.Must().SequenceEqual([
            "Post-release binding check: once this release is out, these Compze packages would fail at runtime against each other.",
            "",
            "Failures between published packages, which this release neither causes nor fixes, so they don't fail it:",
            "",
            "ReleasedPackage 1.0.0 (published) against Library 2.0.0 (published):",
            "  MissingMember: System.String Greeter::Greet() is missing"
         ]);
   }

   /// <summary>
   /// As in <see cref="When_the_binding_check_runs.and_the_only_failure_is_between_published_packages"/>, and besides, PackageOfThisRelease 1.0.0 calls a method<br/>
   /// that only an unreleased build of Library has.
   /// </summary>
   public class and_a_failure_involves_a_package_of_this_release_beside_one_between_published_packages : When_the_binding_check_runs
   {
      readonly BindingCheckRun _run;

      public and_a_failure_involves_a_package_of_this_release_beside_one_between_published_packages()
      {
         var libraryTheReleasedPackageWasCompiledAgainst = Packages.Pack(LibraryId, "1.0.0", LibraryWithGreet);
         var releasedPackage = Packages.Pack(ReleasedPackageId, "1.0.0", PackageCallingGreet, libraryTheReleasedPackageWasCompiledAgainst);
         var newestPublishedLibrary = Packages.Pack(LibraryId, "2.0.0", "public class Greeter { }");
         var buildOfTheUnreleasedLibrarySource = Packages.Pack(LibraryId, "2.0.0-unreleased-source", """public class Greeter { public string Farewell() => "bye"; }""");
         var packageOfThisRelease = Packages.Pack(PackageOfThisReleaseId, "1.0.0", "public static class Leaving { public static string Leave() => new Greeter().Farewell(); }", buildOfTheUnreleasedLibrarySource);
         _run = BindingCheckRun.Of(thisRelease: [packageOfThisRelease], published: [releasedPackage, newestPublishedLibrary]);
      }

      [XF] public void it_exits_with_1_so_the_release_fails_the_check() => _run.ExitCode.Must().Be(1);

      [XF] public void it_prints_the_failure_involving_this_release_first_and_the_one_between_published_packages_in_a_section_of_its_own() =>
         _run.PrintedLines.Must().SequenceEqual([
            "Post-release binding check: once this release is out, these Compze packages would fail at runtime against each other.",
            "",
            "Failures that involve a package of this release, which fail it:",
            "",
            "PackageOfThisRelease 1.0.0 (this release) against Library 2.0.0 (published):",
            "  MissingMember: System.String Greeter::Farewell() is missing",
            "",
            "Failures between published packages, which this release neither causes nor fixes, so they don't fail it:",
            "",
            "ReleasedPackage 1.0.0 (published) against Library 2.0.0 (published):",
            "  MissingMember: System.String Greeter::Greet() is missing"
         ]);
   }
}
