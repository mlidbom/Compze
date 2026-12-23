using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using static Compze.Tessaging.Engine.HandlerRegistration._private.HandlerBinder<Compze.DependencyInjection.Abstractions.IScopeResolver>;

namespace Compze.Tessaging.Typermedia;

///<summary>Registers tuery handlers whose parameters are resolved from the scope.</summary>
public static class ITueryHandlerRegistrarMI
{
   extension(ITueryHandlerRegistrar @this)
   {
      public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(
         Func<TTuery, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(
         Func<TTuery, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TResult>(
         Func<TTuery, TDependency1, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TResult>(
         Func<TTuery, TDependency1, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TResult>(
         Func<TTuery, TDependency1, TDependency2, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TResult>(
         Func<TTuery, TDependency1, TDependency2, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
         where TResult : class
         where TDependency1 : class
         where TDependency2 : class
         where TDependency3 : class
         where TDependency4 : class
         where TDependency5 : class
         where TDependency6 : class
         where TDependency7 : class
         where TDependency8 : class
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(Bind(handler)));

      public ITueryHandlerRegistrar ForTuery<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, TResult>(
         Func<TTuery, TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TDependency8, TDependency9, TDependency10, TDependency11, TDependency12, TDependency13, TDependency14, TDependency15, Task<TResult>> handler)
         where TTuery : ITuery<TResult>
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
         => @this.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(Bind(handler)));
   }
}
