namespace Heimevernet_Prosjekt.Models;

/// <summary>
/// The result of checking a resource type before it is saved: Valid, or which rule was broken (help with AI).
/// An enum instead of a text or null, so the caller can see exactly what went wrong
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/enum">Enumeration types (C#)</seealso>
public enum ResourceTypeValidation
{
    Valid,
    NameMissing,
    NameTooLong,
    ExamplesTooLong,
    NameTaken,
    OtherTypeCannotBeRenamed
}