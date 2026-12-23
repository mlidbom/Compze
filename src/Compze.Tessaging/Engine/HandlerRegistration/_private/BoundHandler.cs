namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A handler or an observer that takes its dependencies as parameters, bound to get them from what it runs in: its unit of<br/>
/// work or its scope. <see cref="HandlerBinder{TContext}"/> binds it.</summary>
///<typeparam name="TDelegate">The bound form, which takes the tessage and what the handler runs in, and no dependencies.</typeparam>
sealed class BoundHandler<TDelegate> where TDelegate : Delegate
{
   internal BoundHandler(TDelegate handler, IReadOnlyList<Type> dependencies)
   {
      Handler = handler;
      Dependencies = dependencies;
   }

   internal TDelegate Handler { get; }

   ///<summary>The service types the container must supply for the handler to run: those its parameters ask for.</summary>
   internal IReadOnlyList<Type> Dependencies { get; }
}
