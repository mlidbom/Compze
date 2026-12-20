namespace Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer;

static class TeventTableSchemaStrings
{
   public const string TableName = "Tevent";

   public const string ReadOrderType = "decimal(38,19)";

   public const string TaggregateId = "TaggregateId"; //Not nameof so that code refactoring does not break storage
   public const string InsertedVersion = "InsertedVersion"; //Not nameof so that code refactoring does not break storage
   public const string EffectiveVersion = "EffectiveVersion"; //Not nameof so that code refactoring does not break storage
   public const string InsertionOrder = "InsertionOrder"; //Not nameof so that code refactoring does not break storage
   public const string ReadOrder = "ReadOrder"; //Not nameof so that code refactoring does not break storage

   public const string TargetTevent = "TargetTevent"; //Not nameof so that code refactoring does not break storage
   public const string RefactoringType = "RefactoringType"; //Not nameof so that code refactoring does not break storage
   public const string UtcTimeStamp = "UtcTimeStamp"; //Not nameof so that code refactoring does not break storage
   public const string SqlInsertTimeStamp = "SqlInsertTimeStamp"; //Not nameof so that code refactoring does not break storage
   public const string TeventType = "TeventType"; //Not nameof so that code refactoring does not break storage
   public const string TeventId = "TeventId"; //Not nameof so that code refactoring does not break storage
   public const string Tevent = "Tevent"; //Not nameof so that code refactoring does not break storage
}