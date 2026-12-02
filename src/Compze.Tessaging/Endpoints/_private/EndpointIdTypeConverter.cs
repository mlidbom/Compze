using System.ComponentModel;
using System.Globalization;

namespace Compze.Tessaging.Endpoints._private;

///<summary>Converts a <see cref="EndpointId"/> to and from the text of the <see cref="Guid"/> it holds, for what reads types through<br/>
/// <see cref="TypeDescriptor"/>, such as Newtonsoft reading a dictionary keyed by ids. <see cref="EndpointId"/> carries it as its<br/>
/// <see cref="TypeConverterAttribute"/>.</summary>
sealed class EndpointIdTypeConverter : TypeConverter
{
   public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

   public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
      value is string text ? new EndpointId(Guid.Parse(text)) : base.ConvertFrom(context, culture, value);

   public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

   public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) =>
      destinationType == typeof(string) && value is EndpointId id ? id.Value.ToString() : base.ConvertTo(context, culture, value, destinationType);
}
