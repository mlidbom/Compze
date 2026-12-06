namespace Compze.Sql.Common._internal;

///<summary>Settings of a driver's connection string, as the driver's connection string builder <typeparamref name="TSettings"/> writes them:<br/>
/// what a <see cref="ConnectionSource{TConnection,TSettings}"/>'s connections open with. Two are equal when they write the same.</summary>
sealed class ConnectionSettings<TSettings> : IEquatable<ConnectionSettings<TSettings>> where TSettings : DbConnectionStringBuilder, new()
{
   ///<summary>No settings.</summary>
   internal static readonly ConnectionSettings<TSettings> None = new("");

   ///<summary>The settings as the driver's builder writes them.</summary>
   readonly string _written;

   ConnectionSettings(string written) => _written = written;

   ///<summary>The settings <paramref name="setThem"/> sets on the driver's empty connection string builder.</summary>
   internal static ConnectionSettings<TSettings> SetBy(Action<TSettings> setThem)
   {
      var builder = new TSettings();
      setThem(builder);
      return new ConnectionSettings<TSettings>(builder.ConnectionString);
   }

   ///<summary>The settings of <paramref name="connectionString"/>, all of it.</summary>
   internal static ConnectionSettings<TSettings> Of(string connectionString) => new(new TSettings { ConnectionString = connectionString }.ConnectionString);

   ///<summary>These settings, then <paramref name="more"/>, which win where both set the same keyword.</summary>
   internal ConnectionSettings<TSettings> Then(ConnectionSettings<TSettings> more)
   {
      var builder = AsBuilder();
      more.ApplyTo(builder);
      return new ConnectionSettings<TSettings>(builder.ConnectionString);
   }

   ///<summary>Whether these settings have each of <paramref name="others"/> already.</summary>
   internal bool Include(ConnectionSettings<TSettings> others) => Then(others).Equals(this);

   ///<summary>Sets each of these settings on <paramref name="builder"/>, by its keyword.</summary>
   ///<remarks>Through a plain <see cref="DbConnectionStringBuilder"/>, whose keys are those its connection string sets: a driver's builder has a<br/>
   /// key for every keyword it knows.</remarks>
   internal void ApplyTo(TSettings builder)
   {
      var set = new DbConnectionStringBuilder { ConnectionString = _written };
      foreach(string keyword in set.Keys) builder[keyword] = set[keyword];
   }

   ///<summary>A driver's builder with these settings: a setting they don't have reads as the driver's default.</summary>
   internal TSettings AsBuilder() => new() { ConnectionString = _written };

   public bool Equals(ConnectionSettings<TSettings>? other) => other is not null && string.Equals(_written, other._written, StringComparison.Ordinal);
   public override bool Equals(object? obj) => Equals(obj as ConnectionSettings<TSettings>);
   public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_written);

   ///<summary>The settings as the driver's builder writes them: a connection string, with its password if it has one.</summary>
   internal string AsConnectionString() => _written;
}
