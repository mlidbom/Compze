using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>The four dimensions of the PCT case executing on this async flow.</summary>
public static class TestEnvPluggableComponents
{
   extension(TestEnv)
   {
      public static SqlLayer SqlLayer => PCTAttribute.SqlLayer;
      public static DIContainer DIContainer => PCTAttribute.DIContainer;
      public static Serializer Serializer => PCTAttribute.Serializer;
      public static Transport Transport => PCTAttribute.Transport;
   }
}
