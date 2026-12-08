using Compze.Tests.Infrastructure.Matrix;
using Xunit;
using Xunit.v3;

namespace Compze.Tests.Infrastructure.XUnit;

static class TestCasePluggableComponentsExtractor
{
   public static PluggableComponents ToPluggableComponents() =>
      new(PCTAttribute.SqlLayer, PCTAttribute.DIContainer, PCTAttribute.Transport);

   ///<summary>The pluggable components the running test runs with, when it is a <see cref="PCTAttribute"/> test. Null when it isn't,<br/>
   /// such as a plain fact, or when no test runs on this async context, such as while a fixture is created.</summary>
   ///<remarks>A <see cref="PCTAttribute"/> test whose components can't be read throws, saying why.</remarks>
   public static PluggableComponents? TryExtractPluggableComponents() => TheRunningTestIsAPCTTest() ? ToPluggableComponents() : null;

   static bool TheRunningTestIsAPCTTest() =>
      TestContext.Current.TestMethod is IXunitTestMethod { Method: var method } && method.IsDefined(typeof(PCTAttribute), inherit: true);
}
