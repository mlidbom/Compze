namespace Compze.Internals.SystemCE;

///<summary>Contains extensions on <see cref="string"/></summary>
public static partial class StringCE
{
   extension(string @this)
   {
      ///<summary>The string with each occurrence of <paramref name="oldValue"/> replaced by <paramref name="newValue"/>,<br/>
      /// finding <paramref name="oldValue"/> by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public string ReplaceOrdinal(string oldValue, string newValue) => @this.Replace(oldValue, newValue, StringComparison.Ordinal);

      ///<summary>Whether the string contains <paramref name="value"/>,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public bool ContainsOrdinal(string value) => @this.Contains(value, StringComparison.Ordinal);

      ///<summary>Whether the string contains <paramref name="value"/>,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public bool ContainsOrdinal(char value) => @this.Contains(value, StringComparison.Ordinal);

      ///<summary>The string's hash code for an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public int GetHashCodeOrdinal() => @this.GetHashCode(StringComparison.Ordinal);

      ///<summary>Whether the string starts with <paramref name="start"/>,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public bool StartsWithOrdinal(string start) => @this.StartsWith(start, StringComparison.Ordinal);

      ///<summary>Whether the string starts with <paramref name="start"/>,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public bool StartsWithOrdinal(char start) => @this.StartsWith(start, StringComparison.Ordinal);

      ///<summary>Whether the string ends with <paramref name="ending"/>,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public bool EndsWithOrdinal(string ending) => @this.EndsWith(ending, StringComparison.Ordinal);

      ///<summary>Whether the string ends with <paramref name="ending"/>,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public bool EndsWithOrdinal(char ending) => @this.EndsWith(ending, StringComparison.Ordinal);

      ///<summary>The index of the first occurrence of <paramref name="character"/> in the string, or -1 when it has none,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public int IndexOfOrdinal(char character) => @this.IndexOf(character, StringComparison.Ordinal);

      ///<summary>The index of the first occurrence of <paramref name="value"/> in the string, or -1 when it has none,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public int IndexOfOrdinal(string value) => @this.IndexOf(value, StringComparison.Ordinal);

      ///<summary>The index of the first occurrence of <paramref name="character"/> in the string at or after <paramref name="startIndex"/>,<br/>
      /// or -1 when it has none there, by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public int IndexOfOrdinal(char character, int startIndex) => @this.IndexOf(character, startIndex, StringComparison.Ordinal);

      ///<summary>The index of the first occurrence of <paramref name="value"/> in the string at or after <paramref name="startIndex"/>,<br/>
      /// or -1 when it has none there, by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public int IndexOfOrdinal(string value, int startIndex) => @this.IndexOf(value, startIndex, StringComparison.Ordinal);

      ///<summary>The index of the last occurrence of <paramref name="character"/> in the string, or -1 when it has none,<br/>
      /// by an <see cref="StringComparison.Ordinal">ordinal</see> comparison: char by char, case-sensitive, by no culture's rules.</summary>
      public int LastIndexOfOrdinal(char character) => @this.LastIndexOf(character, StringComparison.Ordinal);

      ///<summary>Whether the string contains <paramref name="value"/>,<br/>
      /// by an <see cref="StringComparison.OrdinalIgnoreCase">ordinal comparison that ignores case</see>: char by char, by no culture's rules.</summary>
      public bool ContainsOrdinalIgnoreCase(string value) => @this.Contains(value, StringComparison.OrdinalIgnoreCase);

      ///<summary>Whether the string starts with <paramref name="start"/>,<br/>
      /// by an <see cref="StringComparison.OrdinalIgnoreCase">ordinal comparison that ignores case</see>: char by char, by no culture's rules.</summary>
      public bool StartsWithOrdinalIgnoreCase(string start) => @this.StartsWith(start, StringComparison.OrdinalIgnoreCase);

      ///<summary>Whether the string ends with <paramref name="ending"/>,<br/>
      /// by an <see cref="StringComparison.OrdinalIgnoreCase">ordinal comparison that ignores case</see>: char by char, by no culture's rules.</summary>
      public bool EndsWithOrdinalIgnoreCase(string ending) => @this.EndsWith(ending, StringComparison.OrdinalIgnoreCase);
   }

   extension(string? @this)
   {
      ///<summary>Whether the string and <paramref name="other"/> are equal,<br/>
      /// by an <see cref="StringComparison.OrdinalIgnoreCase">ordinal comparison that ignores case</see>: char by char, by no culture's rules.<br/>
      /// As <see cref="string.Equals(string?, string?, StringComparison)"/> does, it takes two nulls as equal, and a null and a string as not,<br/>
      /// and may be called on a null.</summary>
      public bool EqualsOrdinalIgnoreCase(string? other) => string.Equals(@this, other, StringComparison.OrdinalIgnoreCase);
   }
}
