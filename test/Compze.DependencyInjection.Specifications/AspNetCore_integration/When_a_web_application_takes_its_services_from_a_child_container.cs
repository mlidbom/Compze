using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Extensions.Hosting;
using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using static Compze.Must.MustActions;

namespace Compze.DependencyInjection.Specifications.AspNetCore_integration;

///<summary>A web application whose services come from a child container of a built Compze container, through the<br/>
/// <see cref="IChildContainerHostIntegration"/> that the container's adapter registers: as a consumer composes a web front end<br/>
/// beside the rest of its application, sharing the application's singletons.</summary>
public class When_a_web_application_takes_its_services_from_a_child_container
{
   [DependencyInjectionContainerMatrix] public async Task it_resolves_the_parents_singleton_as_the_same_instance_the_parent_resolves()
   {
      await using var composition = WebApplicationOnAChildContainer.Build();
      composition.Application.Services.GetRequiredService<IApplicationSingleton>().Must().Be(composition.Parent.Resolve<IApplicationSingleton>());
   }

   [DependencyInjectionContainerMatrix] public async Task it_resolves_a_service_that_the_web_application_registers()
   {
      await using var composition = WebApplicationOnAChildContainer.Build();
      composition.Application.Services.GetRequiredService<IWebApplicationService>().Must().BeExactType<WebApplicationService>();
   }

   [DependencyInjectionContainerMatrix] public async Task the_parent_does_not_resolve_a_service_that_the_web_application_registers()
   {
      await using var composition = WebApplicationOnAChildContainer.Build();
      Invoking(() => composition.Parent.Resolve<IWebApplicationService>()).Must().Throw<Exception>();
   }

   interface IApplicationSingleton;
   class ApplicationSingleton : IApplicationSingleton;

   interface IWebApplicationService;
   class WebApplicationService : IWebApplicationService;

   ///<summary>A built Compze container holding <see cref="IApplicationSingleton"/>, and a web application whose services come from a<br/>
   /// child container of it, to which the web application adds <see cref="IWebApplicationService"/>. The web application isn't started.</summary>
   sealed class WebApplicationOnAChildContainer : IAsyncDisposable
   {
      internal IDependencyInjectionContainer Parent { get; }
      internal WebApplication Application { get; }

      WebApplicationOnAChildContainer(IDependencyInjectionContainer parent, WebApplication application)
      {
         Parent = parent;
         Application = application;
      }

      internal static WebApplicationOnAChildContainer Build()
      {
         var parentBuilder = DependencyInjectionContainerFactory.CreateContainerBuilder();
         parentBuilder.Registrar.Register(Singleton.For<IApplicationSingleton>().CreatedBy(() => new ApplicationSingleton()));
         DependencyInjectionContainerFactory.RegisterChildContainerHostIntegration(parentBuilder);
         var parent = parentBuilder.Build();

         var webApplicationBuilder = WebApplication.CreateBuilder();
         parent.Resolve<IChildContainerHostIntegration>().UseChildContainerAsServiceProviderFor(webApplicationBuilder.Host);
         webApplicationBuilder.Services.AddSingleton<IWebApplicationService>(_ => new WebApplicationService());
         return new WebApplicationOnAChildContainer(parent, webApplicationBuilder.Build());
      }

      public async ValueTask DisposeAsync()
      {
         await Application.DisposeAsync();
         await Parent.DisposeAsync();
      }
   }
}
