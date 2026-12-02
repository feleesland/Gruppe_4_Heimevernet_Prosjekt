using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Models.Entities;

/// <summary>
/// What kind of answer a question has
/// </summary>
public enum AttributeKind
{
    YesNo,   // ☑ e.g. "Hengerfeste"
    Number,  // 🔢 e.g. "Antall seter", "Effekt (kW)"
    Choice,  // ◉ one of the Options, e.g. "B;BE;C"
    Text     // ✎ free text
}

/// <summary>
/// One question for a resource type, e.g. "Hengerfeste" for Bil. Admin decides the questions, the owner answers them (help with AI)
/// </summary>
public class ResourceAttribute
{
    public int Id { get; init; }
    public int ResourceTypeId { get; init; }
    public ResourceType ResourceType { get; init; } = null!;

    public string Label { get; init; } = string.Empty;
    public AttributeKind Kind { get; init; }

    // Choice: the options separated by ";" (e.g. "B;BE;C")
    public string? Options { get; init; }

    // Number: the unit shown after the number (e.g. "kW", "tonn")
    public string? Unit { get; init; }

    public int SortOrder { get; set; }

    // Hidden instead of deleted, so answers that are already given are kept
    public bool IsHidden { get; init; }
}

/// <summary>
/// One answer: "this car has a tow bar". Saved as text, e.g. "true", "5" or "BE"
/// </summary>
public class ResourceAttributeValue
{
    public int Id { get; init; }
    public int ResourceId { get; init; }
    public Resource Resource { get; init; } = null!;
    public int ResourceAttributeId { get; init; }
    public ResourceAttribute ResourceAttribute { get; init; } = null!;
    public string Value { get; set; } = string.Empty;
}