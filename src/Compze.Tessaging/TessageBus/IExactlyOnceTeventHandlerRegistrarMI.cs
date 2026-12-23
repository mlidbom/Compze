using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;
using static Compze.Tessaging.Engine.HandlerRegistration._private.HandlerBinder<Compze.UnitOfWork.IUnitOfWorkResolver>;

namespace Compze.Tessaging.TessageBus;

///<summary>Registers tevent handlers with dependencies resolved from the handling unit of work.</summary>
public static class IExactlyOnceTeventHandlerRegistrarMI
{
   extension(IExactlyOnceTeventHandlerRegistrar @this)
   {
      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent>(
         Action<TTevent> handler)
         where TTevent : ITevent
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent>(
         Func<TTevent, Task> handler)
         where TTevent : ITevent
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1>(
         Action<TTevent, TDependency1> handler)
         where TTevent : ITevent
         where TDependency1 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1>(
         Func<TTevent, TDependency1, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2>(
         Action<TTevent, TDependency1, TDependency2> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2>(
         Func<TTevent, TDependency1, TDependency2, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3>(
         Action<TTevent, TDependency1, TDependency2, TDependency3> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         where TDependency13 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         where TDependency13 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         where TDependency13 : class
         where TDependency14 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         where TDependency13 : class
         where TDependency14 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         where TDependency13 : class
         where TDependency14 : class
         where TDependency15 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(Bind(handler)));

      public IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         where TDependency10 : class
         where TDependency11 : class
         where TDependency12 : class
         where TDependency13 : class
         where TDependency14 : class
         where TDependency15 : class
         => @this.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(Bind(handler)));
   }
}
