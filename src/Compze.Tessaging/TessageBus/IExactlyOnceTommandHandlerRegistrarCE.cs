using Compze.DependencyInjection;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Convenience overloads for <see cref="IExactlyOnceTommandHandlerRegistrar"/> â€” the same shapes<br/>
/// <see cref="TessageBusHandlerRegistrarCE"/> gives the full registrar: extra lambda parameters are resolved from the unit of<br/>
/// work executing the tommand, or the handler takes just the tommand.</summary>
public static class IExactlyOnceTommandHandlerRegistrarCE
{
   extension(IExactlyOnceTommandHandlerRegistrar @this)
   {
      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, Task> handler)
         where TTommand : IExactlyOnceTommand
         => @this.ForTommand<TTommand>((tommand, _) => handler(tommand));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task> handler)
         where TTommand : IExactlyOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>()));

      public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task> handler)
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
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>(), unitOfWork.Resolve<TDependency15>()));
   }
}
