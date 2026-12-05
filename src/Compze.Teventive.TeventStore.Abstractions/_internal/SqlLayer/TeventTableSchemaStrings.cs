namespace Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer;

static class TeventTableSchemaStrings
{
   public const string TableName = "Tevent";

   public const string ReadOrderType = "decimal(38,19)";

   public const string TaggregateId = nameof(TaggregateId);
   public const string InsertedVersion = nameof(InsertedVersion);
   public const string EffectiveVersion = nameof(EffectiveVersion);
   public const string InsertionOrder = nameof(InsertionOrder);
   public const string ReadOrder = nameof(ReadOrder);

   public const string TargetTevent = nameof(TargetTevent);
   public const string RefactoringType = nameof(RefactoringType);
   public const string UtcTimeStamp = nameof(UtcTimeStamp);
   public const string SqlInsertTimeStamp = nameof(SqlInsertTimeStamp);
   public const string TeventType = nameof(TeventType);
   public const string TeventId = nameof(TeventId);
   public const string Tevent = nameof(Tevent);
}