using System.ComponentModel;

namespace Compze.Abstractions.Serialization._internal;

///<summary>The <see cref="TypeConverter"/> by which a value can be stored as invariant text and restored from that text.</summary>
static class TypeConverterForText
{
   internal static TypeConverter? Of(Type type)
   {
      var converter = TypeDescriptor.GetConverter(type);
      var converterType = converter.GetType();
      // These component-design converters convert to and from a component's name, not its value.
      if(converterType == typeof(TypeConverter) || converterType == typeof(ComponentConverter) || converterType == typeof(ReferenceConverter)
      || converterType.FullName == "System.Windows.Forms.Design.DataSourceConverter") return null;
      return converter.CanConvertFrom(typeof(string)) && converter.CanConvertTo(typeof(string)) ? converter : null;
   }
}
