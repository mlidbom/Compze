using Compze.DependencyInjection;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>Convenience overloads for <see cref="ITypermediaTommandHandlerRegistrar"/> — the same shapes<br/>
/// <see cref="TypermediaHandlerRegistrarCE"/> gives the full registrar: extra lambda parameters are resolved from the unit of<br/>
/// work executing the tommand, or the handler takes just the tommand.</summary>
public static class ITypermediaTommandHandlerRegistrarCE
{
   extension(ITypermediaTommandHandlerRegistrar @this)
   {
      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(
         Action<TTommand> handler)
         where TTommand : ITommand
         => @this.ForTommand<TTommand>((tommand, _) => handler(tommand));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, Task> handler)
         where TTommand : ITommand
         => @this.ForTommand<TTommand>((tommand, _) => handler(tommand));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Action<TTommand, TDependency1> handler)
         where TTommand : ITommand
         where TDependency1 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Action<TTommand, TDependency1, TDependency2> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Action<TTommand, TDependency1, TDependency2, TDependency3> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task> handler)
         where TTommand : ITommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.ForTommand<TTommand>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task> handler)
         where TTommand : ITommand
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

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(
         Func<TTommand, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         => @this.ForTommand<TTommand, TResult>((tommand, _) => handler(tommand));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(
         Func<TTommand, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         => @this.ForTommand<TTommand, TResult>((tommand, _) => handler(tommand));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TResult>(
         Func<TTommand, TDependency1, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TResult>(
         Func<TTommand, TDependency1, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TResult>(
         Func<TTommand, TDependency1, TDependency2, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TResult>(
         Func<TTommand, TDependency1, TDependency2, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>(), unitOfWork.Resolve<TDependency15>()));

      public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task<TResult>> handler)
         where TTommand : ITommand<TResult>
         where TResult : class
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
         => @this.ForTommand<TTommand, TResult>((tommand, unitOfWork) => handler(tommand, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>(), unitOfWork.Resolve<TDependency15>()));
   }
}
