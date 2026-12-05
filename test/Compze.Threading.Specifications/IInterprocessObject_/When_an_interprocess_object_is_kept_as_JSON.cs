using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class When_an_interprocess_object_is_kept_as_JSON : UniversalTestBase
{
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   readonly List<IDisposable> _instances = [];

   protected override void DisposeInternal()
   {
      _instances.ForEach(it => it.Dispose());
      _directory.Delete(recursive: true);
   }

   /// <summary>An instance of the interprocess object, as each process that shares it creates one of its own.</summary>
   IInterprocessObject<T> AnInstance<T>(JsonSerializerOptions? options = null) where T : class, new()
   {
      var created = InterprocessObjectInScope.Open(MutexScopeMatrixAttribute.Current, _directory.Name, IInterprocessObjectSerializer.Json<T>(options), () => new T(), maxBytes: 4 * 1024, _directory);
      _instances.Add(created);
      return created;
   }

   public class Named
   {
      public string Name { get; set; } = "Default";
   }

   public class and_an_instance_updates_it : When_an_interprocess_object_is_kept_as_JSON
   {
      public and_an_instance_updates_it() => AnInstance<Named>().Update(it => it.Name = "Updated");

      [MutexScopeMatrix] public void another_instance_reads_the_update() => AnInstance<Named>().Read(it => it.Name).Must().Be("Updated");
   }

   public class WithANumber
   {
      public double Number { get; set; }
   }

   public class and_an_instance_whose_options_allow_NaN_updates_a_number_to_NaN : When_an_interprocess_object_is_kept_as_JSON
   {
      static readonly JsonSerializerOptions AllowingNaN = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

      public and_an_instance_whose_options_allow_NaN_updates_a_number_to_NaN() => AnInstance<WithANumber>(AllowingNaN).Update(it => it.Number = double.NaN);

      [MutexScopeMatrix] public void another_instance_with_the_same_options_reads_NaN() => AnInstance<WithANumber>(AllowingNaN).Read(it => it.Number).Must().Satisfy(double.IsNaN);
   }
}
