using Compze.DependencyInjection;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Registers deferred tommand handlers whose dependencies are resolved from the inbox's unit of work.</summary>
public static class DeferredTessageBusHandlerRegistrarCE
{
   extension(DeferredTessageBusHandlerRegistrar @this)
   {
      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         => @this.ForTommand<TTommand>((tommand, _) => handler(tommand), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>()), order, transactionTimeout);

      public DeferredTessageBusHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>(), unitOfWork.Resolve<TDependency15>()), order, transactionTimeout);
   }
}
