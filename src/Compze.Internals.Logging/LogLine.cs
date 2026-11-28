using System.Globalization;
using System.Text;
using Compze.Internals.Logging._private;

namespace Compze.Internals.Logging;

///<summary>
/// One line a logger hands to the <see cref="ILogBackend"/>: how severe it is, which code logged it, its message, and the
/// exception it reports, if any.
///</summary>
public sealed class LogLine
{
   internal LogLine(LogLevel level, Type sourceType, string callerMember, string messageTemplate, IReadOnlyList<object?> templateValues, Exception? exception)
   {
      Level = level;
      SourceType = sourceType;
      CallerMember = callerMember;
      MessageTemplate = messageTemplate;
      TemplateValues = templateValues;
      Exception = exception;
   }

   ///<summary>How severe the line is.</summary>
   public LogLevel Level { get; }

   ///<summary>
   /// The type the logger that logged the line was made for, by <see cref="CompzeLogger.For{T}"/>,
   /// <see cref="CompzeLogger.For(Type)"/> or <see cref="CompzeLogger.Log{T}"/>.
   ///</summary>
   public Type SourceType { get; }

   ///<summary>The name of the method or property that logged the line.</summary>
   public string CallerMember { get; }

   ///<summary>
   /// The message, as a template in the syntax Serilog uses: each <c>{name}</c> is a hole, filled by the value at the same
   /// position in <see cref="TemplateValues"/>, and a doubled brace (<c>{{</c> or <c>}}</c>) stands for one literal brace.<br/>
   /// A message logged as plain text arrives as a template with its braces doubled and no holes.
   ///</summary>
   public string MessageTemplate { get; }

   ///<summary>The values that fill the holes in <see cref="MessageTemplate"/>, in the order the holes appear.</summary>
   public IReadOnlyList<object?> TemplateValues { get; }

   ///<summary>The exception the line reports, or null when it reports none.</summary>
   public Exception? Exception { get; }

   ///<summary>
   /// The message as text: <see cref="MessageTemplate"/> with each hole filled by its value from <see cref="TemplateValues"/>,<br/>
   /// and each doubled brace made one. For a backend that writes text rather than templates.
   ///</summary>
   ///<remarks>
   /// A hole's alignment and format, as in <c>{Ratio,8:F2}</c>, apply to its value, formatted with the invariant culture, and a<br/>
   /// null value is written <c>(null)</c>. The text is made at each call, so a backend that doesn't call this pays nothing.
   ///</remarks>
   public string RenderedMessage()
   {
      var template = MessageTemplate;
      var values = TemplateValues;
      if(template.AsSpan().IndexOfAny('{', '}') < 0) return template;

      var output = StringBuilderPool.Rent(template.Length + values.Count * 16);
      var holeIndex = 0;
      var i = 0;
      while(i < template.Length)
      {
         var c = template[i];
         if(c == '{')
         {
            if(i + 1 < template.Length && template[i + 1] == '{') { output.Append('{'); i += 2; continue; }
            var holeEnd = template.IndexOf('}', i + 1, StringComparison.Ordinal);
            if(holeEnd < 0) { output.Append(c); i++; continue; }
            AppendHoleValue(output, template.AsSpan(i + 1, holeEnd - i - 1), holeIndex < values.Count ? values[holeIndex] : null);
            holeIndex++;
            i = holeEnd + 1;
         } else if(c == '}' && i + 1 < template.Length && template[i + 1] == '}')
         {
            output.Append('}');
            i += 2;
         } else
         {
            output.Append(c);
            i++;
         }
      }
      return StringBuilderPool.ToStringAndReturn(output);
   }

   static void AppendHoleValue(StringBuilder output, ReadOnlySpan<char> holeSpec, object? value)
   {
      // holeSpec looks like "Name", "Name,10", "Name:F1", or "Name,10:F1". We only need the format and alignment to render the value.
      var alignment = 0;
      string? format = null;

      var colonIdx = holeSpec.IndexOf(':');
      var commaIdx = holeSpec.IndexOf(',');
      if(commaIdx >= 0 && (colonIdx < 0 || commaIdx < colonIdx))
      {
         var alignEnd = colonIdx >= 0 ? colonIdx : holeSpec.Length;
         _ = int.TryParse(holeSpec[(commaIdx + 1)..alignEnd], out alignment);
      }
      if(colonIdx >= 0) format = holeSpec[(colonIdx + 1)..].ToString();

      var rendered = value switch
      {
         null                                              => "(null)",
         IFormattable f when !string.IsNullOrEmpty(format) => f.ToString(format, CultureInfo.InvariantCulture),
         IFormattable f                                    => f.ToString(format: null, CultureInfo.InvariantCulture),
         _                                                 => value.ToString() ?? ""
      };

      if(alignment == 0) output.Append(rendered);
      else if(alignment > 0) output.Append(rendered.PadLeft(alignment));
      else output.Append(rendered.PadRight(-alignment));
   }
}
