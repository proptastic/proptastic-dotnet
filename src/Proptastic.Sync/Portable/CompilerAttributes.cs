// The attributes C# 9 to 14 compile against, which .NET Standard 2.1 lacks: the compiler finds
// each by its name, so each is in the namespace .NET has it in. Internal, and the friends that
// see them on .NET 10 take .NET's own first.
#pragma warning disable IDE0161 // a file of several namespaces can't be file-scoped

namespace System.Runtime.CompilerServices
{
    /// <summary>Marks an <c>init</c> accessor.</summary>
    internal static class IsExternalInit;

    /// <summary>Marks a type with <c>required</c> members.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
    internal sealed class RequiredMemberAttribute : Attribute;

    /// <summary>Names a compiler feature a member needs.</summary>
    /// <param name="featureName">The feature.</param>
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
    internal sealed class CompilerFeatureRequiredAttribute(string featureName) : Attribute
    {
        /// <summary>The feature.</summary>
        public string FeatureName { get; } = featureName;

        /// <summary>Whether a compiler that doesn't know it may still use the member.</summary>
        public bool IsOptional { get; init; }
    }

    /// <summary>The caller's expression for a parameter.</summary>
    /// <param name="parameterName">The parameter it's of.</param>
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    internal sealed class CallerArgumentExpressionAttribute(string parameterName) : Attribute
    {
        /// <summary>The parameter it's of.</summary>
        public string ParameterName { get; } = parameterName;
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>A constructor that sets every <c>required</c> member.</summary>
    [AttributeUsage(AttributeTargets.Constructor, Inherited = false)]
    internal sealed class SetsRequiredMembersAttribute : Attribute;

    /// <summary>Members not null once the method returns.</summary>
    /// <param name="members">The members.</param>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
    internal sealed class MemberNotNullAttribute(params string[] members) : Attribute
    {
        /// <summary>The members.</summary>
        public string[] Members { get; } = members;
    }

    /// <summary>Members not null once the method returns <paramref name="returnValue"/>.</summary>
    /// <param name="returnValue">What it returns.</param>
    /// <param name="members">The members.</param>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
    internal sealed class MemberNotNullWhenAttribute(bool returnValue, params string[] members) : Attribute
    {
        /// <summary>What it returns.</summary>
        public bool ReturnValue { get; } = returnValue;

        /// <summary>The members.</summary>
        public string[] Members { get; } = members;
    }
}

namespace System.Runtime.CompilerServices
{
    /// <summary>The method a collection expression of the type is built by.</summary>
    /// <param name="builderType">The type it's on.</param>
    /// <param name="methodName">Its name.</param>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, Inherited = false)]
    internal sealed class CollectionBuilderAttribute(Type builderType, string methodName) : Attribute
    {
        /// <summary>The type it's on.</summary>
        public Type BuilderType { get; } = builderType;

        /// <summary>Its name.</summary>
        public string MethodName { get; } = methodName;
    }
}
