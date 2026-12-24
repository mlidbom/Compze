using System.ComponentModel;
using System.Globalization;

namespace Compze.Abstractions._private;

#pragma warning disable CA1812 // Instantiated by TypeDescriptor through EntityId's [TypeConverter(typeof(...))] attribute.
///<summary>Converts a <see cref="EntityId"/> to and from the text of the <see cref="Guid"/> it holds, for what reads types through<br/>
/// <see cref="TypeDescriptor"/>. <see cref="EntityId"/> carries it as its<br/>
/// <see cref="TypeConverterAttribute"/>.</summary>
sealed class EntityIdTypeConverter : TypeConverter
{
   public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

   public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
      value is string text ? EntityId.Parse(text) : base.ConvertFrom(context, culture, value);

   public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

   public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) =>
      destinationType == typeof(string) && value is EntityId id ? id.Value.ToString() : base.ConvertTo(context, culture, value, destinationType);
}
