
namespace System.Runtime.CompilerServices;
/// <summary>Indicates that compiler support for a particular feature is required for the location where this attribute is applied.</summary>
// Token: 0x02000786 RID: 1926
[AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
public sealed class CompilerFeatureRequiredAttribute : Attribute
{
    /// <summary>Initializes a <see cref="T:System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute" /> instance for the passed in compiler feature.</summary>
    /// <param name="featureName">The name of the required compiler feature.</param>
    // Token: 0x0600837D RID: 33661 RVA: 0x00AB5F3C File Offset: 0x00AB5F3C
    public CompilerFeatureRequiredAttribute(string featureName)
    {
        this.FeatureName = featureName;
    }

    /// <summary>The name of the compiler feature.</summary>
    // Token: 0x17000F9D RID: 3997
    // (get) Token: 0x0600837E RID: 33662 RVA: 0x00AB5F4C File Offset: 0x00AB5F4C
    public string FeatureName { get; }

    /// <summary>Gets a value that indicates whether the compiler can choose to allow access to the location where this attribute is applied if it does not understand <see cref="P:System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute.FeatureName" />.</summary>
    /// <returns>
    ///   <see langword="true" /> to let the compiler choose to allow access to the location where this attribute is applied if it does not understand <see cref="P:System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute.FeatureName" />; otherwise, <see langword="false" />.</returns>
    // Token: 0x17000F9E RID: 3998
    // (get) Token: 0x0600837F RID: 33663 RVA: 0x00AB5F54 File Offset: 0x00AB5F54
    // (set) Token: 0x06008380 RID: 33664 RVA: 0x00AB5F5C File Offset: 0x00AB5F5C
    public bool IsOptional { get; set; }


    /// <summary>The <see cref="P:System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute.FeatureName" /> used for the ref structs C# feature.</summary>
    // Token: 0x0400169D RID: 5789
    public const string RefStructs = "RefStructs";

    /// <summary>The <see cref="P:System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute.FeatureName" /> used for the required members C# feature.</summary>
    // Token: 0x0400169E RID: 5790
    public const string RequiredMembers = "RequiredMembers";
}