using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ConsumersTheReleaseMayBreak;

/// <summary>
/// <c>C-Find-ConsumersTheReleaseMayBreak</c> runs on the commit of a release of three packages, each at a version of its own, as before<br/>
/// Compze's one version, with a consumer repository that uses two of them:
/// <list type="bullet">
/// <item>Compze.Tenancy 2.1.0, last released as 2.0.0, which makes Tenant internal, a type the consumer names.</item>
/// <item>Compze.Library 1.1.0, last released as 1.0.0 at a later commit than Compze.Tenancy, which makes Registrar internal, a type a class<br/>
/// of the consumer's derives from; adds Farewell to IGreeter, which a class of the consumer's implements; removes Shout, a member of<br/>
/// an extension block that the consumer calls; removes GreeterFormatting and its two extensions; and removes Greetings.Goodbye,<br/>
/// which the consumer doesn't call.</item>
/// <item>Compze.Newcomer 0.1.0, never released before.</item>
/// </list>
/// </summary>
public class When_a_release_changes_what_a_consumer_uses : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   ConsumerRepository _consumer = null!;

   public When_a_release_changes_what_a_consumer_uses() => Given(repository =>
   {
      var tenancy = repository.AddPackageWithAVersionOfItsOwn("Compze.Tenancy", "2.0.0");
      tenancy.WriteSourceFile("Tenant.cs", "namespace Compze.Tenancy;", "public class Tenant;");
      repository.Commit("Add tenancy");
      repository.Release(tenancy);

      var library = repository.AddPackageWithAVersionOfItsOwn("Compze.Library");
      library.WriteSourceFile("Registrar.cs", "namespace Compze.Library;", "public class Registrar;");
      library.WriteSourceFile("IGreeter.cs", "namespace Compze.Library;", "public interface IGreeter", "{", "   string Greet();", "}");
      library.WriteSourceFile("GreeterCE.cs",
                              "namespace Compze.Library;",
                              "public static class GreeterCE",
                              "{",
                              "   extension(IGreeter @this)",
                              "   {",
                              "      public string Shout() => @this.Greet().ToUpperInvariant();",
                              "   }",
                              "}");
      library.WriteSourceFile("Greetings.cs",
                              "namespace Compze.Library;",
                              "public static class Greetings",
                              "{",
                              "   public static string Hello() => \"Hello\";",
                              "   public static string Goodbye() => \"Goodbye\";",
                              "}");
      library.WriteSourceFile("GreeterFormatting.cs",
                              "namespace Compze.Library;",
                              "public static class GreeterFormatting",
                              "{",
                              "   public static string Whisper(this IGreeter greeter) => greeter.Greet().ToLowerInvariant();",
                              "   extension(IGreeter greeter) { public int GreetingLength => greeter.Greet().Length; }",
                              "}");
      repository.Commit("Add the library");
      repository.Release(library);

      _consumer = repository.AddConsumerRepository();
      var app = _consumer.AddProject("App/App.csproj");
      app.ReferencePackage(library.Id, library.Version);
      app.ReferencePackage(tenancy.Id, tenancy.Version);
      _consumer.WriteFile("App/AppRegistrar.cs", "using Compze.Library;", "class AppRegistrar : Registrar;");
      _consumer.WriteFile("App/Greeter.cs",
                          "using Compze.Library;",
                          "class Greeter : IGreeter",
                          "{",
                          "   public string Greet() => Greetings.Hello();",
                          "   public string Loudly() => this.Shout();",
                          "   public string Quietly() => this.Whisper();",
                          "   public int Length() => this.GreetingLength;",
                          "}");
      _consumer.WriteFile("App/Tenants.cs", "using Compze.Tenancy;", "static class Tenants", "{", "   public static Tenant? Current { get; set; }", "}");
      _consumer.Commit("Use the library and tenancy");

      tenancy.WriteSourceFile("Tenant.cs", "namespace Compze.Tenancy;", "internal class Tenant;");
      tenancy.SetVersion("2.1.0");
      library.WriteSourceFile("Registrar.cs", "namespace Compze.Library;", "internal class Registrar;");
      library.WriteSourceFile("IGreeter.cs", "namespace Compze.Library;", "public interface IGreeter", "{", "   string Greet();", "   string Farewell();", "}");
      library.WriteSourceFile("GreeterCE.cs", "namespace Compze.Library;", "public static class GreeterCE", "{", "}");
      library.WriteSourceFile("GreeterFormatting.cs", "namespace Compze.Library;", "internal static class GreeterFormatting;");
      library.WriteSourceFile("Greetings.cs", "namespace Compze.Library;", "public static class Greetings", "{", "   public static string Hello() => \"Hello\";", "}");
      library.SetVersion("1.1.0");
      repository.AddPackageWithAVersionOfItsOwn("Compze.Newcomer", "0.1.0");
      repository.Commit("Prepare the release");
   });

   protected override ScriptRun Run(ScenarioRepository repository) =>
      repository.RunDevScriptsCommand($"C-Find-ConsumersTheReleaseMayBreak -Repositories '{_consumer.Root}'");

   [XF] public void it_succeeds() => Outcome.ExitCode.Must().Be(0);

   [XF] public void it_names_the_last_release_it_compares_each_package_with() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- Compze.Library 1.1.0, last released as `Compze.Library/v1.0.0`",
                                                         "- Compze.Newcomer 0.1.0, never released before: it can break nothing",
                                                         "- Compze.Tenancy 2.1.0, last released as `Compze.Tenancy/v2.0.0`"));

   [XF] public void it_lists_the_type_made_internal_by_the_package_released_at_the_earlier_commit_with_the_consumer_line_that_names_it() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- **type removed** `Compze.Tenancy.Tenant`: `public class Tenant`",
                                                         "  - searched for `Tenant`; 1 line:",
                                                         "    - Consumer `App/Tenants.cs:4`: `public static Tenant? Current { get; set; }`"));

   [XF] public void it_lists_the_type_made_internal_with_the_consumer_line_that_derives_from_it() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- **type removed** `Compze.Library.Registrar`: `public class Registrar`",
                                                         "  - searched for `Registrar`; 1 line:",
                                                         "    - Consumer `App/AppRegistrar.cs:2`: `class AppRegistrar : Registrar;`"));

   [XF] public void it_lists_the_member_added_to_an_interface_with_the_consumer_class_that_implements_the_interface() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- **member added to an interface** in `Compze.Library.IGreeter`: `string Farewell()`",
                                                         "  - searched for a type deriving from or implementing `IGreeter`; 1 line:",
                                                         "    - Consumer `App/Greeter.cs:2`: `class Greeter : IGreeter`"));

   [XF] public void it_lists_the_extension_block_member_removed_with_the_consumer_line_that_calls_it() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- **member removed** in `Compze.Library.GreeterCE`: `extension(IGreeter @this) string Shout()`",
                                                         "  - searched for `Shout`; 1 line:",
                                                         "    - Consumer `App/Greeter.cs:5`: `public string Loudly() => this.Shout();`"));

   [XF] public void it_lists_the_method_removed_that_no_consumer_calls_as_used_by_no_consumer() =>
      Outcome.PrintedText.Split("### Used by no consumer searched")[1].Must().Contain("- **member removed** in `Compze.Library.Greetings`: `public static string Goodbye()`");

   [XF] public void it_finds_the_call_to_an_extension_method_when_its_declaring_type_is_removed() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- **member removed** in `Compze.Library.GreeterFormatting`: `public static string Whisper(this IGreeter greeter)`",
                                                         "  - searched for `Whisper`; 1 line:",
                                                         "    - Consumer `App/Greeter.cs:6`: `public string Quietly() => this.Whisper();`"));

   [XF] public void it_finds_the_use_of_an_extension_block_property_when_its_declaring_type_is_removed() =>
      Outcome.PrintedText.Must().Contain(ScriptRun.Lines("- **member removed** in `Compze.Library.GreeterFormatting`: `extension(IGreeter greeter) int GreetingLength { get; }`",
                                                         "  - searched for `GreetingLength`; 1 line:",
                                                         "    - Consumer `App/Greeter.cs:7`: `public int Length() => this.GreetingLength;`"));
}
