using System.Text;

namespace Compze.Tessaging._internal.Transport;

///<summary>The wire represents text in UTF-8. Invalid UTF-16 must be detected before an outbox row commits or a pipe writer owns an exchange.</summary>
static class TransportText
{
   internal static readonly UTF8Encoding Utf8 = new(false, true);
}
