using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

// ReSharper disable MemberCanBeInternal Read and written by Compze's serializer.

namespace Compze.SerializedDataMigrations.Specifications.TheStoredTypes;

///<summary>A tevent about a <see cref="Receipt"/>, which the clerk subscribes to in every build.</summary>
public interface IReceiptTevent : IExactlyOnceTevent;

///<summary>A <see cref="Receipt"/> was filed, as the build of version 1 has it.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed class ReceiptFiled(Receipt receipt) : IReceiptTevent
{
   public TessageId Id { get; private set; } = TessageId.New();
   public Receipt Receipt { get; private set; } = receipt;
}

///<summary>A <see cref="ReceiptFiled"/> as the build of version 0 had it.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed class ReceiptFiledAsOfVersion0(ReceiptAsOfVersion0 receipt) : IReceiptTevent
{
   public TessageId Id { get; private set; } = TessageId.New();
   public ReceiptAsOfVersion0 Receipt { get; private set; } = receipt;
}
