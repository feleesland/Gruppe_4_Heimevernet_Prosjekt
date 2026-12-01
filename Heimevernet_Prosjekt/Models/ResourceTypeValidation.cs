namespace Heimevernet_Prosjekt.Models;

// The result of checking a resource type before it is saved: Valid, or which rule was broken (help with AI)
// An enum instead of a text or null, so the caller can see exactly what went wrong
// Docs: https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/enum
public enum ResourceTypeValidation
{
    Valid,
    NameMissing,
    NameTooLong,
    ExamplesTooLong,
    NameTaken,
    OtherTypeCannotBeRenamed
}