using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Tests.Infrastructure.Matrix;

///<summary>What the <see cref="PCTAttribute"/> specification running on this async flow runs on.</summary>
public static class TestEnv
{
   ///<summary>The SQL layer of the <see cref="PCTAttribute"/> specification running on this async flow. Read outside one, it throws.</summary>
   public static SqlLayer SqlLayer => PCTAttribute.SqlLayer;
}
