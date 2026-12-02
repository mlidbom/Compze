// ReSharper disable UnusedMember.Local Must reads the members of these classes by reflection, which is what these specifications specify

namespace Compze.Must.Specifications;

public class When_a_value_has_fields_that_its_base_classes_declare : UniversalTestBase
{
   public class given_two_values_that_differ_only_in_a_private_field_of_their_base_class : When_a_value_has_fields_that_its_base_classes_declare
   {
      readonly SubclassOfAClassWithAPrivateField _actual = new("actual");
      readonly SubclassOfAClassWithAPrivateField _expected = new("expected");

      [XF] public void DeepEqual_throws() => Invoking(() => _actual.Must().DeepEqual(_expected)).Must().Throw<AssertionFailedException>();

      [XF] public void DeepEqualInternal_does_not_throw() => _actual.Must().DeepEqualInternal(_expected);

      [XF] public void DeepEqualPublic_does_not_throw() => _actual.Must().DeepEqualPublic(_expected);
   }

   public class given_two_values_that_differ_only_in_a_private_auto_property_of_their_base_class : When_a_value_has_fields_that_its_base_classes_declare
   {
      readonly SubclassOfAClassWithAPrivateAutoProperty _actual = new("actual");
      readonly SubclassOfAClassWithAPrivateAutoProperty _expected = new("expected");

      string DeepEqualFailureMessage() => Invoking(() => _actual.Must().DeepEqual(_expected)).Must().Throw<AssertionFailedException>().Which.Message;

      [XF] public void DeepEqual_throws_and_its_message_shows_the_field_that_holds_the_auto_propertys_value_under_the_auto_propertys_name() =>
         DeepEqualFailureMessage().Must().Contain("""
                                                  -  "PrivateAutoProperty": "expected"
                                                  +  "PrivateAutoProperty": "actual"
                                                  """);
   }

   public class one_of_which_a_field_of_a_subclass_with_the_same_name_hides : When_a_value_has_fields_that_its_base_classes_declare
   {
      public class given_two_values_that_differ_only_in_the_hidden_field : one_of_which_a_field_of_a_subclass_with_the_same_name_hides
      {
         readonly SubclassWithACodePageFieldOfItsOwn _actual = new(codePageOfTheBaseClass: 1, codePageOfTheSubclass: 3);
         readonly SubclassWithACodePageFieldOfItsOwn _expected = new(codePageOfTheBaseClass: 2, codePageOfTheSubclass: 3);

         string DeepEqualFailureMessage() => Invoking(() => _actual.Must().DeepEqual(_expected)).Must().Throw<AssertionFailedException>().Which.Message;

         [XF] public void DeepEqual_throws_and_its_message_shows_both_fields_the_hidden_one_qualified_with_the_name_of_the_class_that_declares_it() =>
            DeepEqualFailureMessage().Must().Be(""""

                                                --------------------------------------------------
                                                Failing assertion:
                                                --------------------------------------------------
                                                _actual.Must().DeepEqual(_expected)
                                                --------------------------------------------------
                                                Diff:
                                                --------------------------------------------------
                                                --- expected
                                                +++ actual
                                                @@ -1,5 +1,5 @@
                                                 {
                                                   "$type": "Compze.Must.Specifications.When_a_value_has_fields_that_its_base_classes_declare+SubclassWithACodePageFieldOfItsOwn, Compze.Must.Specifications",
                                                -  "ClassWithACodePageField.CodePage": 2,
                                                +  "ClassWithACodePageField.CodePage": 1,
                                                   "CodePage": 3
                                                 }

                                                --------------------------------------------------
                                                _actual was a Compze.Must.Specifications.When_a_value_has_fields_that_its_base_classes_declare.SubclassWithACodePageFieldOfItsOwn with:
                                                --------------------------------------------------
                                                JSON:
                                                --------------------------------------------------
                                                {
                                                  "$type": "Compze.Must.Specifications.When_a_value_has_fields_that_its_base_classes_declare+SubclassWithACodePageFieldOfItsOwn, Compze.Must.Specifications",
                                                  "ClassWithACodePageField.CodePage": 1,
                                                  "CodePage": 3
                                                }
                                                --------------------------------------------------
                                                _expected was a Compze.Must.Specifications.When_a_value_has_fields_that_its_base_classes_declare.SubclassWithACodePageFieldOfItsOwn with:
                                                --------------------------------------------------
                                                JSON:
                                                --------------------------------------------------
                                                {
                                                  "$type": "Compze.Must.Specifications.When_a_value_has_fields_that_its_base_classes_declare+SubclassWithACodePageFieldOfItsOwn, Compze.Must.Specifications",
                                                  "ClassWithACodePageField.CodePage": 2,
                                                  "CodePage": 3
                                                }
                                                --------------------------------------------------
                                                """");
      }

      public class given_two_values_that_differ_only_in_the_field_that_hides_it : one_of_which_a_field_of_a_subclass_with_the_same_name_hides
      {
         readonly SubclassWithACodePageFieldOfItsOwn _actual = new(codePageOfTheBaseClass: 1, codePageOfTheSubclass: 3);
         readonly SubclassWithACodePageFieldOfItsOwn _expected = new(codePageOfTheBaseClass: 1, codePageOfTheSubclass: 4);

         [XF] public void DeepEqual_throws() => Invoking(() => _actual.Must().DeepEqual(_expected)).Must().Throw<AssertionFailedException>();
      }
   }

   public class one_of_which_a_property_of_a_subclass_with_the_same_name_hides : When_a_value_has_fields_that_its_base_classes_declare
   {
      readonly SubclassWithAValueProperty _actual = new(valueField: "actual field", valueProperty: "property");
      readonly SubclassWithAValueProperty _expected = new(valueField: "expected field", valueProperty: "property");

      string DeepEqualFailureMessage() => Invoking(() => _actual.Must().DeepEqual(_expected)).Must().Throw<AssertionFailedException>().Which.Message;

      [XF] public void DeepEqual_throws_and_its_message_shows_the_field_qualified_with_the_name_of_the_class_that_declares_it_beside_the_property() =>
         DeepEqualFailureMessage().Must().Contain("""
                                                  -  "ClassWithAValueField.Value": "expected field",
                                                  +  "ClassWithAValueField.Value": "actual field",
                                                     "Value": "property"
                                                  """);
   }

   class ClassWithAPrivateField(string privateField)
   {
      readonly string _privateField = privateField;

      public string PrivateField() => _privateField;
   }

   class SubclassOfAClassWithAPrivateField(string privateFieldOfTheBaseClass) : ClassWithAPrivateField(privateFieldOfTheBaseClass);

   class ClassWithAPrivateAutoProperty(string privateAutoProperty)
   {
      string PrivateAutoProperty { get; } = privateAutoProperty;

      public string ValueOfThePrivateAutoProperty() => PrivateAutoProperty;
   }

   class SubclassOfAClassWithAPrivateAutoProperty(string privateAutoPropertyOfTheBaseClass) : ClassWithAPrivateAutoProperty(privateAutoPropertyOfTheBaseClass);

   /// <summary>Like <see cref="System.Text.Encoding"/>, whose <c>_codePage</c> System.Text.OSEncoding hides with a <c>_codePage</c> of its own.</summary>
   class ClassWithACodePageField(int codePage)
   {
      internal readonly int CodePage = codePage;
   }

   class SubclassWithACodePageFieldOfItsOwn(int codePageOfTheBaseClass, int codePageOfTheSubclass) : ClassWithACodePageField(codePageOfTheBaseClass)
   {
      internal new readonly int CodePage = codePageOfTheSubclass;
   }

   class ClassWithAValueField(string valueField)
   {
      public readonly string Value = valueField;
   }

   class SubclassWithAValueProperty(string valueField, string valueProperty) : ClassWithAValueField(valueField)
   {
      public new string Value { get; } = valueProperty;
   }
}
