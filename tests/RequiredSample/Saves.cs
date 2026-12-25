namespace RequiredSample;

/// <summary>A game's save, as Unity code writes one: no positional constructor, each member required.</summary>
public record Save
{
    public required string Name { get; init; }

    public required int Level { get; set; }

    // a required field, which Any<T>() sets as it sets a required property
#pragma warning disable CA1051
    public required bool Hard;
#pragma warning restore CA1051
}

/// <summary>A save with a slot of its own, which its base's required members are part of.</summary>
public record SlotSave : Save
{
    public required int Slot { get; init; }
}

/// <summary>A save whose constructor sets its required members from its parameters, and says so.</summary>
public record Restored
{
    [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
    public Restored(string Name, int Level) => (this.Name, this.Level) = (Name, Level);

    public required string Name { get; init; }

    public required int Level { get; init; }
}

/// <summary>A save whose constructor takes nothing and sets its required members as it says.</summary>
public record Fresh
{
    [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
    public Fresh() => (Name, Level) = ("new", 1);

    public required string Name { get; init; }

    public required int Level { get; init; }
}
