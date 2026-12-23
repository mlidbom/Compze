namespace Compze.Tessaging.Engine.HandlerRegistration._private;

//The synchronous handlers that return nothing.
static partial class HandlerBinder<TContext>
{
   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage>(
      Action<TTessage> handler)
      => new((tessage, _) => handler(tessage),
             []);

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1>(
      Action<TTessage, TDependency1> handler)
      where TDependency1 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context)),
             SuppliedByContainer(typeof(TDependency1)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2>(
      Action<TTessage, TDependency1, TDependency2> handler)
      where TDependency1 : class
      where TDependency2 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3>(
      Action<TTessage, TDependency1, TDependency2, TDependency3> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      where TDependency8 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      where TDependency8 : class
      where TDependency9 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10> handler)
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
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11> handler)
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
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12> handler)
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
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13> handler)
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
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context), Get<TDependency13>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14> handler)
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
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context), Get<TDependency13>(context), Get<TDependency14>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13), typeof(TDependency14)));

   internal static BoundHandler<Action<TTessage, TContext>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15>(
      Action<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15> handler)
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
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context), Get<TDependency8>(context), Get<TDependency9>(context), Get<TDependency10>(context), Get<TDependency11>(context), Get<TDependency12>(context), Get<TDependency13>(context), Get<TDependency14>(context), Get<TDependency15>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7), typeof(TDependency8), typeof(TDependency9), typeof(TDependency10), typeof(TDependency11), typeof(TDependency12), typeof(TDependency13), typeof(TDependency14), typeof(TDependency15)));
}
