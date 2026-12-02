using Compze.DependencyInjection;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Registers tevent observers with dependencies resolved from the observation scope.</summary>
public static class ITeventObservationRegistrarCE
{
   extension(ITeventObservationRegistrar @this)
   {
      public ITeventObservationRegistrar ForTevent<TTevent>(Action<TTevent> observer) where TTevent : ITevent
         => @this.ForTevent<TTevent>((tevent, _) => observer(tevent));

      public ITeventObservationRegistrar ForTevent<TTevent>(Func<TTevent, Task> observer) where TTevent : ITevent
         => @this.ForTevent<TTevent>((tevent, _) => observer(tevent));

      public ITeventObservationRegistrar ForTevent<TTevent, TDependency1>(Action<TTevent, TDependency1> observer) where TTevent : ITevent
                                                                                                                 where TDependency1 : class
         => @this.ForTevent<TTevent>((tevent, scope) => observer(tevent, scope.Resolve<TDependency1>()));

      public ITeventObservationRegistrar ForTevent<TTevent, TDependency1>(Func<TTevent, TDependency1, Task> observer) where TTevent : ITevent
                                                                                                                     where TDependency1 : class
         => @this.ForTevent<TTevent>((tevent, scope) => observer(tevent, scope.Resolve<TDependency1>()));

      public ITeventObservationRegistrar ForTevent<TTevent, TDependency1, TDependency2>(Action<TTevent, TDependency1, TDependency2> observer) where TTevent : ITevent
                                                                                                                                             where TDependency1 : class
                                                                                                                                             where TDependency2 : class
         => @this.ForTevent<TTevent>((tevent, scope) => observer(tevent, scope.Resolve<TDependency1>(), scope.Resolve<TDependency2>()));

      public ITeventObservationRegistrar ForTevent<TTevent, TDependency1, TDependency2>(Func<TTevent, TDependency1, TDependency2, Task> observer) where TTevent : ITevent
                                                                                                                                                 where TDependency1 : class
                                                                                                                                                 where TDependency2 : class
         => @this.ForTevent<TTevent>((tevent, scope) => observer(tevent, scope.Resolve<TDependency1>(), scope.Resolve<TDependency2>()));

      public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent>(Action<IReadOnlyList<TTevent>> observer) where TTevent : ITevent
         => @this.ForTeventsOfEachUnitOfWork<TTevent>((tevents, _) => observer(tevents));

      public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent>(Func<IReadOnlyList<TTevent>, Task> observer) where TTevent : ITevent
         => @this.ForTeventsOfEachUnitOfWork<TTevent>((tevents, _) => observer(tevents));

      public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent, TDependency1>(Action<IReadOnlyList<TTevent>, TDependency1> observer) where TTevent : ITevent
                                                                                                                                      where TDependency1 : class
         => @this.ForTeventsOfEachUnitOfWork<TTevent>((tevents, scope) => observer(tevents, scope.Resolve<TDependency1>()));

      public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent, TDependency1>(Func<IReadOnlyList<TTevent>, TDependency1, Task> observer) where TTevent : ITevent
                                                                                                                                          where TDependency1 : class
         => @this.ForTeventsOfEachUnitOfWork<TTevent>((tevents, scope) => observer(tevents, scope.Resolve<TDependency1>()));

      public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent, TDependency1, TDependency2>(Action<IReadOnlyList<TTevent>, TDependency1, TDependency2> observer) where TTevent : ITevent
                                                                                                                                                                  where TDependency1 : class
                                                                                                                                                                  where TDependency2 : class
         => @this.ForTeventsOfEachUnitOfWork<TTevent>((tevents, scope) => observer(tevents, scope.Resolve<TDependency1>(), scope.Resolve<TDependency2>()));

      public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent, TDependency1, TDependency2>(Func<IReadOnlyList<TTevent>, TDependency1, TDependency2, Task> observer) where TTevent : ITevent
                                                                                                                                                                      where TDependency1 : class
                                                                                                                                                                      where TDependency2 : class
         => @this.ForTeventsOfEachUnitOfWork<TTevent>((tevents, scope) => observer(tevents, scope.Resolve<TDependency1>(), scope.Resolve<TDependency2>()));
   }
}
