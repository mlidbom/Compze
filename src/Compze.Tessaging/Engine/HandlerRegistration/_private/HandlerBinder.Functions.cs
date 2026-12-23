namespace Compze.Tessaging.Engine.HandlerRegistration._private;

//The handlers that return something: a result, a task, or a task of a result.
static partial class HandlerBinder<TContext>
{
   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TResult>(
      Func<TTessage, TResult> handler)
      => new((tessage, _) => handler(tessage),
             []);

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TResult>(
      Func<TTessage, TDependency1, TResult> handler)
      where TDependency1 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context)),
             SuppliedByContainer(typeof(TDependency1)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TResult>(
      Func<TTessage, TDependency1, TDependency2, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult> handler)
      where TDependency1 : class
      where TDependency2 : class
      where TDependency3 : class
      where TDependency4 : class
      where TDependency5 : class
      where TDependency6 : class
      where TDependency7 : class
      => new((tessage, context) => handler(tessage, Get<TDependency1>(context), Get<TDependency2>(context), Get<TDependency3>(context), Get<TDependency4>(context), Get<TDependency5>(context), Get<TDependency6>(context), Get<TDependency7>(context)),
             SuppliedByContainer(typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7)));

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult> handler)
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

   internal static BoundHandler<Func<TTessage, TContext, TResult>> Bind<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
      Func<TTessage, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult> handler)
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
