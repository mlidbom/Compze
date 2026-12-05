using System.Text;

namespace Compze.Tessaging._internal.Transport;

///<summary>The wire represents text in UTF-8, through an encoding that throws on invalid UTF-16 rather than replacing it. What Compze's<br/>
/// serializer writes is always valid UTF-16: System.Text.Json writes UTF-8, and replaces invalid text with U+FFFD. A failure's detail, the<br/>
/// text of an exception, may not be.</summary>
static class TransportText
{
   internal static readonly UTF8Encoding Utf8 = new(false, true);
}
