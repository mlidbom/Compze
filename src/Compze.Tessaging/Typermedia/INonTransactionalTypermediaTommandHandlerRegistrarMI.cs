using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._private;
using static Compze.Tessaging.Engine.HandlerRegistration._private.HandlerBinder<Compze.DependencyInjection.Abstractions.IScopeResolver>;

namespace Compze.Tessaging.Typermedia;

///<summary>Registers handlers of <see cref="INonTransactionalTypermediaTommand"/>s that take their dependencies as parameters, each<br/>
/// resolved from the fresh scope the handler runs in: a domain method such as<br/>
/// <c>static void SendPasswordReset(SendPasswordResetEmailTommand tommand, Mailer mailer, CancellationToken cancellationToken)</c>,<br/>
/// registered by its types as <c>ForTommand&lt;SendPasswordResetEmailTommand, Mailer&gt;(SendPasswordReset)</c>.</summary>
///<remarks>Each form comes synchronous and asynchronous, for a tommand with and without a result, and with and without a<br/>
/// <see cref="CancellationToken"/> as the handler's last parameter: the token of the call it serves, cancelled at the call's deadline,<br/>
/// when its caller cancels or disconnects, or when the endpoint is forced to stop. The forms without the token take up to 15<br/>
/// dependencies, as the other registrars' do; those with it take up to 14, the most a .NET delegate's 16 parameters leave room for.</remarks>
public static class INonTransactionalTypermediaTommandHandlerRegistrarMI
{
   extension(INonTransactionalTypermediaTommandHandlerRegistrar @this)
   {
      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(
         Action<TTommand> handler)
         where TTommand : INonTransactionalTypermediaTommand
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Action<TTommand, TDependency1> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Action<TTommand, TDependency1, TDependency2> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Action<TTommand, TDependency1, TDependency2, TDependency3> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(
         Action<TTommand, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Action<TTommand, TDependency1, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Action<TTommand, TDependency1, TDependency2, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Action<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, CancellationToken> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, CancellationToken, Task> handler)
         where TTommand : INonTransactionalTypermediaTommand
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
         => @this.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(
         Func<TTommand, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(
         Func<TTommand, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TResult>(
         Func<TTommand, TDependency1, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TResult>(
         Func<TTommand, TDependency1, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TResult>(
         Func<TTommand, TDependency1, TDependency2, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TResult>(
         Func<TTommand, TDependency1, TDependency2, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(
         Func<TTommand, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(
         Func<TTommand, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TResult>(
         Func<TTommand, TDependency1, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TResult>(
         Func<TTommand, TDependency1, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TResult>(
         Func<TTommand, TDependency1, TDependency2, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TResult>(
         Func<TTommand, TDependency1, TDependency2, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, CancellationToken, TResult> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

      public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, CancellationToken, Task<TResult>> handler)
         where TTommand : INonTransactionalTypermediaTommand<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(Bind(handler)));
   }
}
