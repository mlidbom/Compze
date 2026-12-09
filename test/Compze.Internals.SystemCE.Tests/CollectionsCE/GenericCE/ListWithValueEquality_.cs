using Compze.Internals.SystemCE.CollectionsCE.GenericCE;

namespace Compze.Internals.SystemCE.Tests.CollectionsCE.GenericCE;

public class ListWithValueEquality_
{
   public class two_lists_holding_equal_items_in_the_same_order
   {
      readonly ListWithValueEquality<string> _first = ["red", "green"];
      readonly ListWithValueEquality<string> _second = new List<string> { "red", "green" }.ToListWithValueEquality();

      [XF] public void are_equal() => _first.Equals(_second).Must().BeTrue();

      [XF] public void are_equal_as_objects() => _first.Equals((object)_second).Must().BeTrue();

      [XF] public void are_equal_by_the_default_equality_comparer_which_a_record_compares_its_members_with() =>
         EqualityComparer<ListWithValueEquality<string>>.Default.Equals(_first, _second).Must().BeTrue();

      [XF] public void are_equal_by_the_equality_operator() => (_first == _second).Must().BeTrue();

      [XF] public void are_not_unequal_by_the_inequality_operator() => (_first != _second).Must().BeFalse();

      [XF] public void have_the_same_hash_code() => _first.GetHashCode().Must().Be(_second.GetHashCode());

      [XF] public void find_each_other_in_a_hash_set() => new HashSet<ListWithValueEquality<string>> { _first }.Contains(_second).Must().BeTrue();
   }

   public class two_lists_holding_the_same_items_in_another_order
   {
      readonly ListWithValueEquality<string> _first = ["red", "green"];
      readonly ListWithValueEquality<string> _second = ["green", "red"];

      [XF] public void are_not_equal() => _first.Equals(_second).Must().BeFalse();

      [XF] public void are_unequal_by_the_inequality_operator() => (_first != _second).Must().BeTrue();
   }

   public class two_lists_of_which_one_holds_an_item_more
   {
      readonly ListWithValueEquality<string> _first = ["red", "green"];
      readonly ListWithValueEquality<string> _second = ["red", "green", "blue"];

      [XF] public void are_not_equal() => _first.Equals(_second).Must().BeFalse();

      [XF] public void are_not_equal_the_other_way_around() => _second.Equals(_first).Must().BeFalse();
   }

   public class two_empty_lists
   {
      static ListWithValueEquality<string> First => [];
      readonly ListWithValueEquality<string> _second = Array.Empty<string>().ToListWithValueEquality();

      [XF] public void are_equal() => First.Equals(_second).Must().BeTrue();

      [XF] public void have_the_same_hash_code() => First.GetHashCode().Must().Be(_second.GetHashCode());
   }

   public class lists_holding_nulls
   {
      [XF] public void are_equal_when_their_nulls_and_their_other_items_are_at_the_same_indexes() =>
         ((ListWithValueEquality<string?>)[null, "red"]).Equals([null, "red"]).Must().BeTrue();

      [XF] public void have_the_same_hash_code_when_equal() =>
         ((ListWithValueEquality<string?>)[null, "red"]).GetHashCode().Must().Be(((ListWithValueEquality<string?>)[null, "red"]).GetHashCode());

      [XF] public void are_not_equal_when_one_holds_a_null_where_the_other_holds_an_item() =>
         ((ListWithValueEquality<string?>)[null, "red"]).Equals(["green", "red"]).Must().BeFalse();
   }

   public class a_list
   {
      readonly ListWithValueEquality<string> _list = ["red", "green"];
      readonly object _aListOfTheSameItems = new List<string> { "red", "green" };

      [XF] public void is_not_equal_to_null() => _list.Equals(null).Must().BeFalse();

      [XF] public void is_not_equal_to_a_List_holding_the_same_items() => _list.Equals(_aListOfTheSameItems).Must().BeFalse();

      [XF] public void holds_its_items_in_the_order_it_was_made_with() => _list.Must().SequenceEqual(["red", "green"]);

      [XF] public void counts_its_items() => _list.Count.Must().Be(2);

      [XF] public void gives_the_item_at_an_index() => _list[1].Must().Be("green");
   }

   public class lists_of_lists
   {
      [XF] public void are_equal_when_their_lists_hold_equal_items_in_the_same_order() =>
         ((ListWithValueEquality<ListWithValueEquality<int>>)[[1, 2], [3]]).Equals([[1, 2], [3]]).Must().BeTrue();

      [XF] public void are_not_equal_when_one_of_their_lists_differs() =>
         ((ListWithValueEquality<ListWithValueEquality<int>>)[[1, 2], [3]]).Equals([[1, 2], [4]]).Must().BeFalse();
   }

   public class a_list_made_from_a_List_that_changes_afterwards
   {
      readonly List<string> _source = ["red", "green"];
      readonly ListWithValueEquality<string> _list;

      public a_list_made_from_a_List_that_changes_afterwards()
      {
         _list = _source.ToListWithValueEquality();
         _source[0] = "blue";
         _source.Add("yellow");
      }

      [XF] public void still_holds_the_items_it_was_made_with() => _list.Must().SequenceEqual(["red", "green"]);

      [XF] public void still_equals_a_list_of_the_items_it_was_made_with() => _list.Equals(["red", "green"]).Must().BeTrue();
   }

   public class a_list_made_by_a_collection_expression_from_an_array_that_changes_afterwards
   {
      readonly string[] _source = ["red", "green"];
      readonly ListWithValueEquality<string> _list;

      public a_list_made_by_a_collection_expression_from_an_array_that_changes_afterwards()
      {
         _list = [.._source];
         _source[0] = "blue";
      }

      [XF] public void still_holds_the_items_it_was_made_with() => _list.Must().SequenceEqual(["red", "green"]);
   }

   public class a_list_made_from_a_span_that_changes_afterwards
   {
      readonly string[] _source = ["red", "green"];
      readonly ListWithValueEquality<string> _list;

      public a_list_made_from_a_span_that_changes_afterwards()
      {
         _list = ListWithValueEquality.Create(_source);
         _source[0] = "blue";
      }

      [XF] public void still_holds_the_items_it_was_made_with() => _list.Must().SequenceEqual(["red", "green"]);
   }
}
