using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

// ReSharper disable MemberCanBeInternal Read and written by Compze's serializer.

namespace Compze.Tessaging.SerializedDataMigrations.Specifications.TheStoredTypes;

///<summary>Tells an archive to file a <see cref="Receipt"/>, as the build of version 1 has it.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed class FileReceipt(Receipt receipt) : Remotable.ExactlyOnce.Tommand
{
   public Receipt Receipt { get; private set; } = receipt;
}

///<summary>A <see cref="FileReceipt"/> as the build of version 0 had it.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed class FileReceiptAsOfVersion0(ReceiptAsOfVersion0 receipt) : Remotable.ExactlyOnce.Tommand
{
   public ReceiptAsOfVersion0 Receipt { get; private set; } = receipt;
}

///<summary>A tevent about a <see cref="Receipt"/>, which an archive subscribes to in every build.</summary>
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
