namespace Compze.TypeIdentifiers.Sql.Common._internal;

///<summary>Finds the database driver's own failures in a failure that the code between the driver and its caller may have wrapped,<br/>
/// such as Compze's own components do: what an engine's classification of its failures by error code reads.</summary>
static class DriverFailures
{
   ///<summary>Each <typeparamref name="TDriverFailure"/> among <paramref name="failure"/> and the failures it wraps, through<br/>
   /// <see cref="Exception.InnerException"/>, outermost first.</summary>
   internal static IEnumerable<TDriverFailure> In<TDriverFailure>(Exception failure) where TDriverFailure : Exception
   {
      for(var cause = failure; cause != null; cause = cause.InnerException)
         if(cause is TDriverFailure driverFailure) yield return driverFailure;
   }
}
