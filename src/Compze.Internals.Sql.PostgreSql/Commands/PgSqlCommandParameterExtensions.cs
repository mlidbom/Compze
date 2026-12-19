using System.Data;
using Compze.SystemBX;
using Npgsql;
using NpgsqlTypes;

namespace Compze.Internals.Sql.PostgreSql.Commands;

public static class NpgsqlCommandParameterExtensions
{
   public static NpgsqlCommand AddParameter(this NpgsqlCommand @this, string name, int value) => AddParameter(@this, name, NpgsqlDbType.Integer, value);
   public static NpgsqlCommand AddParameter(this NpgsqlCommand @this, string name, long value) => AddParameter(@this, name, NpgsqlDbType.Bigint, value);
   public static NpgsqlCommand AddParameter(this NpgsqlCommand @this, string name, Guid value) => AddParameter(@this, name, NpgsqlDbType.Uuid, value);

   public static NpgsqlCommand AddTimestampWithTimeZone(this NpgsqlCommand @this, string name, DateTime value)
   {
      //todo:review: Review time zone management in all sql layers, in all code using the sql layers, and in Serialization.
      // We must have a well thought out approach for ensuring that all of this behaves sanely and consistently.
      // Start by writing tests exploring how the sql layers and the serializer deals with DateTime instances with all three different kinds when serialized/persisted with one timezone and then read/deserialized in another.
      // How are they converted? Do you get the same Kind back? Does the value change?
      //todo:review: Do we also need a ToLocalTime counterpart of Compze.SystemBX's DateTimeBX.ToUniversalTimeRequiringKind?
      return AddParameter(@this, name, NpgsqlDbType.TimestampTz, value.ToUniversalTimeRequiringKind());
   }

   public static NpgsqlCommand AddVarcharParameter(this NpgsqlCommand @this, string name, int length, string value) => AddParameter(@this, name, NpgsqlDbType.Varchar, value, length);
   public static NpgsqlCommand AddMediumTextParameter(this NpgsqlCommand @this, string name, string value) => AddParameter(@this, name, NpgsqlDbType.Text, value, -1);

   static NpgsqlCommand AddParameter(this NpgsqlCommand @this, NpgsqlParameter parameter)
   {
      @this.Parameters.Add(parameter);
      return @this;
   }

   static NpgsqlCommand AddParameter(NpgsqlCommand @this, string name, NpgsqlDbType type, object value, int length) => @this.AddParameter(new NpgsqlParameter(name, type, length) {Value = value});

   public static NpgsqlCommand AddParameter(this NpgsqlCommand @this, string name, NpgsqlDbType type, object value) => @this.AddParameter(new NpgsqlParameter(name, type) {Value = value});

   public static NpgsqlCommand AddNullableParameter(this NpgsqlCommand @this, string name, NpgsqlDbType type, object? value) => @this.AddParameter(Nullable(new NpgsqlParameter(name, type) {Value = value}));

   static NpgsqlParameter Nullable(NpgsqlParameter @this)
   {
      @this.IsNullable = true;
      @this.Direction = ParameterDirection.Input;
      @this.Value ??= DBNull.Value;
      return @this;
   }
}
