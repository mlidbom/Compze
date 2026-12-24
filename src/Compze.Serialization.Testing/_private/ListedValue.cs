namespace Compze.Serialization.Testing._private;

///<summary>A value the specification listed: of a stored class, and as a sample not yet stored.</summary>
sealed class ListedValue(SampleValue value, Sample sample)
{
   readonly SampleValue _value = value;

   ///<summary>The class it counts as a value of.</summary>
   internal Type StoredClass => _value.StoredClass;

   internal Sample Sample { get; } = sample;

   ///<summary>The name its sample file gets, which is only for reading it: the name it is stored by, or its class's.</summary>
   internal string FileName => _value.StoredName ?? _value.StoredClass.GetFileName();

   public override string ToString() => $"the {Sample.Kind} {(_value.StoredName is {} storedName ? $"stored as {storedName}" : $"written as a {Sample.WrittenAs}")}";
}
