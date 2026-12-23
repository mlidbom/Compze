using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;
using static Compze.Tessaging.Engine.HandlerRegistration._private.HandlerBinder<Compze.UnitOfWork.IUnitOfWorkResolver>;

namespace Compze.Tessaging.TessageBus;

///<summary>Registers deferred tommand handlers whose dependencies are resolved from the inbox's unit of work.</summary>
public static class IDeferredTommandHandlerRegistrarMI
{
   extension(IDeferredTommandHandlerRegistrar @this)
   {
      public IDeferredTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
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
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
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
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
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
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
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
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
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
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);

      public IDeferredTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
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
         => @this.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(Bind(handler)), order, transactionTimeout);
   }
}
