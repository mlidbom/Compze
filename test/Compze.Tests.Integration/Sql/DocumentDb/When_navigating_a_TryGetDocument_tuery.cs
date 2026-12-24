using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb;
using Compze.DocumentDb.Wiring;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Internals.Testing;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_navigating_a_TryGetDocument_tuery : UniversalTestBase
{
   readonly DocumentDbApi _documents = new();
   readonly IDependencyInjectionContainer _container = TestEnv.DIContainer.CreateContainerForTesting(
      registrar => registrar.RequireCommonTestTypeMappings(),
      registrar => registrar.DocumentDb(),
      engine => engine.RegisterTypermediaHandlers(DocumentDbApi.HandleDocumentType<User>));

   IIndependentLocalTypermediaNavigator Navigator => _container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>();

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void a_stored_document_is_returned_as_Some_with_its_data()
   {
      var user = new User { Email = "ada@example.com" };
      Navigator.Execute(_documents.Tommands.Save(user));

      var result = Navigator.Execute(_documents.Tueries.TryGet<User>(user.Id.Value));
      result.Must().Satisfy(it => it is Option<User>.Some { Value.Email: "ada@example.com" });
   }

   [PCT] public void an_absent_document_is_returned_as_None() =>
      Navigator.Execute(_documents.Tueries.TryGet<User>("absent")).Must().Satisfy(it => it is Option<User>.None);
}
