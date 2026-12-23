namespace Compze.Tessaging.Engine.HandlerRegistration._private;

//As the actions, for handlers that take the token of the execution they serve. A .NET delegate has at most 16 parameters.
static partial class HandlerBinder<TContext>
{
   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage>(
      Action<TTessage, CancellationToken> handler)
      => new((tessage, _, cancellationToken) => handler(tessage, cancellationToken),
             []);

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1>(
      Action<TTessage, TDependency1, CancellationToken> handler)
      where TDependency1 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2>(
      Action<TTessage, TDependency1, TDependency2, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      where TDependency8 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, CancellationToken> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      where TDependency8 : class
      where TDependency9 : class
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, CancellationToken> handler)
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
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, CancellationToken> handler)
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
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, CancellationToken> handler)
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
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, CancellationToken> handler)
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
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context), Get<TDependency13>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13)));

   internal static BoundHandler<Action<TTessage, TContext, CancellationToken>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, CancellationToken> handler)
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
      => new((tessage, context, cancellationToken) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context), Get<TDependency13>(context), Get<TDependency14>(context), cancellationToken),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13), typeof(TDependency14)));
}
