using Compze.Must;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1040 //The deliberately ill-designed fixture tessages below are empty marker interfaces on purpose
#pragma warning disable CA1812 //The fixture tessages exist as types for the rules to judge - nothing ever instantiates them

namespace Compze.Tessaging.Specifications.Validation;

///<summary>The public face of the framework's tessage-type design rules: <see cref="TessageTypeDesignRules"/> asserts, up front,
/// what the framework itself would otherwise only assert the first time a type is sent or subscribed to — including the
/// assembly-wide sweep a consumer points at the assemblies declaring their tessage vocabulary.</summary>
public class When_asserting_the_tessage_type_design_rules
{
   [XF] public void the_result_bearing_strictly_local_tommand_kind_itself_fulfills_the_rules() =>
      TessageTypeDesignRules.AssertFulfilledBy(typeof(IStrictlyLocalTommand<>));

   [XF] public void a_concrete_result_bearing_strictly_local_tommand_fulfills_the_rules() =>
      TessageTypeDesignRules.AssertFulfilledBy(typeof(ResultBearingStrictlyLocalTommand));

   [XF] public void a_type_that_is_both_a_tommand_and_a_tevent_is_rejected_naming_both_kinds()
   {
      var rejection = Invoking(() => TessageTypeDesignRules.AssertFulfilledBy(typeof(ITommandTevent)))
                   .Must().Throw<Exception>().Which.Message;
      rejection.Must().Contain(nameof(ITommandTevent));
      rejection.Must().Contain(nameof(ITommand));
      rejection.Must().Contain(nameof(ITevent));
   }

   [XF] public void a_tessage_that_must_be_sent_transactionally_yet_is_typermedia_is_rejected_pointing_at_the_strictly_local_escape()
   {
      var rejection = Invoking(() => TessageTypeDesignRules.AssertFulfilledBy(typeof(TransactionRequiredTypermediaTessage)))
                   .Must().Throw<Exception>().Which.Message;
      rejection.Must().Contain(nameof(TransactionRequiredTypermediaTessage));
      rejection.Must().Contain(nameof(IStrictlyLocalTessage));
   }

   [XF] public void an_endpoint_addressed_tuery_fulfills_the_rules() =>
      TessageTypeDesignRules.AssertFulfilledBy(typeof(Remotable.NonTransactional.Tueries.EndpointAddressedTuery<string>));

   [XF] public void endpoint_addressed_tommands_of_both_kinds_fulfill_the_rules()
   {
      TessageTypeDesignRules.AssertFulfilledBy(typeof(Remotable.AtMostOnce.EndpointAddressedTypermediaTommand<string>));
      TessageTypeDesignRules.AssertFulfilledBy(typeof(Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand<string>));
   }

   [XF] public void an_endpoint_addressed_tessage_that_is_strictly_local_is_rejected() =>
      Invoking(() => TessageTypeDesignRules.AssertFulfilledBy(typeof(IStrictlyLocalEndpointAddressedTuery)))
        .Must().Throw<Exception>().Which.Message.Must().Contain(nameof(IStrictlyLocalTessage));

   [XF] public void an_exactly_once_tommand_that_is_endpoint_addressed_typermedia_is_rejected() =>
      Invoking(() => TessageTypeDesignRules.AssertFulfilledBy(typeof(IExactlyOnceEndpointAddressedTommand)))
        .Must().Throw<Exception>().Which.Message.Must().Contain(nameof(IMustBeSentTransactionally));

   [XF] public void a_tevent_interface_that_fulfills_the_rules_is_valid_for_subscription() =>
      TessageTypeDesignRules.AssertValidForSubscription(typeof(IWellDesignedTevent));

   [XF] public void a_tevent_class_is_rejected_for_subscription_since_it_is_not_an_interface() =>
      Invoking(() => TessageTypeDesignRules.AssertValidForSubscription(typeof(WellDesignedTevent)))
        .Must().Throw<Exception>().Which.Message.Must().Contain($"{nameof(WellDesignedTevent)} is not an interface");

   [XF] public void a_type_that_is_no_tevent_is_rejected_for_subscription() =>
      Invoking(() => TessageTypeDesignRules.AssertValidForSubscription(typeof(ITommand)))
        .Must().Throw<Exception>().Which.Message.Must().Contain(nameof(ITevent));

   [XF] public void a_tevent_interface_that_violates_a_rule_is_rejected_for_subscription_naming_the_kinds_it_combines()
   {
      var rejection = Invoking(() => TessageTypeDesignRules.AssertValidForSubscription(typeof(ITommandTevent)))
                   .Must().Throw<Exception>().Which.Message;
      rejection.Must().Contain(nameof(ITommandTevent));
      rejection.Must().Contain(nameof(ITommand));
   }

   public class sweeping_the_assemblies_declaring_a_tessage_vocabulary : When_asserting_the_tessage_type_design_rules
   {
      readonly string _sweepFailure;

      public sweeping_the_assemblies_declaring_a_tessage_vocabulary() =>
         _sweepFailure = Invoking(() => TessageTypeDesignRules.AssertFulfilledByAllTessageTypesIn(typeof(When_asserting_the_tessage_type_design_rules).Assembly))
                        .Must().Throw<Exception>().Which.Message;

      [XF] public void every_violating_type_is_reported_in_the_one_failure()
      {
         _sweepFailure.Must().Contain(nameof(ITommandTevent));
         _sweepFailure.Must().Contain(nameof(TransactionRequiredTypermediaTessage));
      }

      [XF] public void types_fulfilling_the_rules_are_not_reported() =>
         _sweepFailure.Must().NotContain(nameof(ResultBearingStrictlyLocalTommand));
   }
}

///<summary>A concrete tommand of the result-bearing strictly local kind — the kind the rules once rejected wholesale, now the
/// exemption's pin: strictly local, so requiring a transactional sender contradicts nothing.</summary>
class ResultBearingStrictlyLocalTommand : StrictlyLocal.Tommands.StrictlyLocalTommand<string>;

///<summary>A tevent type that fulfills every rule, as an interface, which can be subscribed to.</summary>
interface IWellDesignedTevent : ITevent;

///<summary>A class of that tevent type, which can't be subscribed to.</summary>
class WellDesignedTevent : IWellDesignedTevent;

///<summary>Deliberately ill-designed: a tessage cannot be both an instruction to act and a statement that something happened.</summary>
interface ITommandTevent : ITommand, ITevent;

///<summary>Deliberately ill-designed: a typermedia tessage may never be sent remotely from within a transaction, so requiring a
/// transactional sender without declaring the tessage strictly local is a contradiction.</summary>
class TransactionRequiredTypermediaTessage : ITypermediaTessage, IMustBeSentTransactionally;

///<summary>Deliberately ill-designed: a strictly local tessage never leaves its process, so it can't be addressed to an endpoint.</summary>
interface IStrictlyLocalEndpointAddressedTuery : IEndpointAddressedTuery<string>, IStrictlyLocalTessage;

///<summary>Deliberately ill-designed: an exactly-once tommand is sent on the bus, within a transaction, and never navigated.</summary>
interface IExactlyOnceEndpointAddressedTommand : IEndpointAddressedTypermediaTommand, IExactlyOnceTommand;
