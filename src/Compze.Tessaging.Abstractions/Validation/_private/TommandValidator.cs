using System.ComponentModel.DataAnnotations;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Validation._private;

static class TommandValidator
{
   public static void AssertTommandIsValid(ITommand tommand)
   {
      var failures = GetValidationFailures(tommand);
      if(failures.Any())
      {
         throw new TommandValidationFailureException(failures);
      }
   }

   static IReadOnlyList<ValidationResult> GetValidationFailures(object tommand)
   {
      var context = new ValidationContext(tommand, serviceProvider: null, items: null);
      var results = new List<ValidationResult>();

      Validator.TryValidateObject(tommand, context, results, validateAllProperties: true);
      return results;
   }
}
