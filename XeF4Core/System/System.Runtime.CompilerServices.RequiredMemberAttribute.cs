using System.ComponentModel;

namespace System.Runtime.CompilerServices;
/// <summary>Specifies that a type has required members or that a member is required.</summary>
// Token: 0x020007E1 RID: 2017
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class RequiredMemberAttribute : Attribute
{
    /// <summary>Initializes a <see cref="T:System.Runtime.CompilerServices.RequiredMemberAttribute" /> instance with default values.</summary>
    // Token: 0x06008473 RID: 33907 RVA: 0x009993FC File Offset: 0x009993FC
    public RequiredMemberAttribute()
    {
    }
}