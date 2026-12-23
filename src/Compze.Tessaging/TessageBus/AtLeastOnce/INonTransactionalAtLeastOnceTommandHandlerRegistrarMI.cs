using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>Registers synchronous and asynchronous handlers with their dependencies drawn from each handling attempt's new scope.</summary>
public static class INonTransactionalAtLeastOnceTommandHandlerRegistrarMI
{
   extension(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar)
   {
      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand>(
         Func<TTommand, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1>(
         Func<TTommand, TDependency1, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2>(
         Func<TTommand, TDependency1, TDependency2, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         where TDependency9 : class
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TommandHandlerResult> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);

      public INonTransactionalAtLeastOnceTommandHandlerRegistrar ForTommand<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
         Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task<TommandHandlerResult>> handler, TommandExecutionPolicy<TTommand> policy)
         where TTommand : IAtLeastOnceTommand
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
         => registrar.Register(Bind(handler ?? throw new ArgumentNullException(nameof(handler))), policy);
   }

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TResult>(Func<TTommand, TResult> handler)
      => new((tommand, _) => () => handler(tommand), []);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TResult>(Func<TTommand, TDependency1, TResult> handler)
      where TDependency1 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         return () => handler(tommand, dependency1);
      }, [typeof(TDependency1)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TResult>(Func<TTommand, TDependency1, TDependency2, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         return () => handler(tommand, dependency1, dependency2);
      }, [typeof(TDependency1), typeof(TDependency2)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         return () => handler(tommand, dependency1, dependency2, dependency3);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      where TDependency8 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      where TDependency8 : class
      where TDependency9 : class
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult> handler)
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
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         var dependency10 = scope.Resolve<TDependency10>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9, dependency10);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult> handler)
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
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         var dependency10 = scope.Resolve<TDependency10>();
         var dependency11 = scope.Resolve<TDependency11>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9, dependency10, dependency11);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult> handler)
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
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         var dependency10 = scope.Resolve<TDependency10>();
         var dependency11 = scope.Resolve<TDependency11>();
         var dependency12 = scope.Resolve<TDependency12>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9, dependency10, dependency11, dependency12);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult> handler)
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
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         var dependency10 = scope.Resolve<TDependency10>();
         var dependency11 = scope.Resolve<TDependency11>();
         var dependency12 = scope.Resolve<TDependency12>();
         var dependency13 = scope.Resolve<TDependency13>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9, dependency10, dependency11, dependency12, dependency13);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult> handler)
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
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         var dependency10 = scope.Resolve<TDependency10>();
         var dependency11 = scope.Resolve<TDependency11>();
         var dependency12 = scope.Resolve<TDependency12>();
         var dependency13 = scope.Resolve<TDependency13>();
         var dependency14 = scope.Resolve<TDependency14>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9, dependency10, dependency11, dependency12, dependency13, dependency14);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13), typeof(TDependency14)]);

   static BoundHandler<Func<TTommand, IScopeResolver, Func<TResult>>> Bind<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(Func<TTommand, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult> handler)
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
      => new((tommand, scope) =>
      {
         var dependency1 = scope.Resolve<TDependency1>();
         var dependency2 = scope.Resolve<TDependency2>();
         var dependency3 = scope.Resolve<TDependency3>();
         var dependency4 = scope.Resolve<TDependency4>();
         var dependency5 = scope.Resolve<TDependency5>();
         var dependency6 = scope.Resolve<TDependency6>();
         var dependency7 = scope.Resolve<TDependency7>();
         var dependency8 = scope.Resolve<TDependency8>();
         var dependency9 = scope.Resolve<TDependency9>();
         var dependency10 = scope.Resolve<TDependency10>();
         var dependency11 = scope.Resolve<TDependency11>();
         var dependency12 = scope.Resolve<TDependency12>();
         var dependency13 = scope.Resolve<TDependency13>();
         var dependency14 = scope.Resolve<TDependency14>();
         var dependency15 = scope.Resolve<TDependency15>();
         return () => handler(tommand, dependency1, dependency2, dependency3, dependency4, dependency5, dependency6, dependency7, dependency8, dependency9, dependency10, dependency11, dependency12, dependency13, dependency14, dependency15);
      }, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13), typeof(TDependency14), typeof(TDependency15)]);
}
