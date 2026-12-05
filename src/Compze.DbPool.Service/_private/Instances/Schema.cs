using System.Security.Cryptography;
using System.Text;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The tables a pool asks for in the databases it reserves, as the statements that create them: a database the service has set up<br/>
/// with them is lent again to a reservation that asks for the same, known by their <see cref="Hash"/>.</summary>
sealed class Schema
{
   ///<summary>No tables: an empty database, as a pool that leaves its schemas to their users asks for.</summary>
   internal static readonly Schema None = new([]);

   Schema(IReadOnlyList<string> statements)
   {
      Statements = statements;
      Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', statements))));
   }

   internal static Schema Of(IReadOnlyList<string> statements) => statements.Count == 0 ? None : new Schema(statements);

   ///<summary>The statements that create the tables, in the order they run.</summary>
   internal IReadOnlyList<string> Statements { get; }

   ///<summary>The SHA-256 hash of the statements, which is the same for the same statements, in the same order.</summary>
   internal string Hash { get; }

   internal bool IsNone => Statements.Count == 0;

   internal bool IsTheSameAs(Schema other) => Hash == other.Hash;

   public override string ToString() => IsNone ? "no tables" : $"the schema {Hash[..12]} of {Statements.Count} statements";
}
