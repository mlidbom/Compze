using Compze.DependencyInjection;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Convenience overloads for <see cref="IBestEffortTeventHandlerRegistrar"/> â€” the same shapes<br/>
/// <see cref="TessageBusHandlerRegistrarCE"/> gives the full registrar, synchronous forms included: no subscription<br/>
/// registered here is exactly-once.</summary>
public static class IBestEffortTeventHandlerRegistrarCE
{
   extension(IBestEffortTeventHandlerRegistrar @this)
   {
      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent>(
         Action<TTevent> handler)
         where TTevent : ITevent
         => @this.ForTevent<TTevent>((tevent, _) => handler(tevent));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent>(
         Func<TTevent, Task> handler)
         where TTevent : ITevent
         => @this.ForTevent<TTevent>((tevent, _) => handler(tevent));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1>(
         Action<TTevent, TDependency1> handler)
         where TTevent : ITevent
         where TDependency1 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1>(
         Func<TTevent, TDependency1, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2>(
         Action<TTevent, TDependency1, TDependency2> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2>(
         Func<TTevent, TDependency1, TDependency2, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3>(
         Action<TTevent, TDependency1, TDependency2, TDependency3> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Action<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler)
         where TTevent : ITevent
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>(), unitOfWork.Resolve<TDependency15>()));

      public IBestEffortTeventHandlerRegistrar ForTevent<TTevent, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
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
         => @this.ForTevent<TTevent>((tevent, unitOfWork) => handler(tevent, unitOfWork.Resolve<TDependency1>(), unitOfWork.Resolve<TDependency2>(), unitOfWork.Resolve<TDependency3>(), unitOfWork.Resolve<TDependency4>(), unitOfWork.Resolve<TDependency5>(), unitOfWork.Resolve<TDependency6>(), unitOfWork.Resolve<TDependency7>(), unitOfWork.Resolve<TDependency8>(), unitOfWork.Resolve<TDependency9>(), unitOfWork.Resolve<TDependency10>(), unitOfWork.Resolve<TDependency11>(), unitOfWork.Resolve<TDependency12>(), unitOfWork.Resolve<TDependency13>(), unitOfWork.Resolve<TDependency14>(), unitOfWork.Resolve<TDependency15>()));
   }
}
