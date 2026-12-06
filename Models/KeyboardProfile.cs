namespace KeySound.Models;

public sealed class KeyAssignment
{
    public string? SoundId { get; set; }
    public double Volume { get; set; } = 80;

    public KeyAssignment Clone() => new()
    {
        SoundId = SoundId,
        Volume = Volume
    };
}

public sealed class KeyboardProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = "Default";
    public string Description { get; set; } = string.Empty;
    public double MasterVolume { get; set; } = 80;
    public string? FallbackSoundId { get; set; } = "soft-click";
    public Dictionary<string, KeyAssignment> KeyAssignments { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    public KeyboardProfile Clone()
    {
        var copy = new KeyboardProfile
        {
            Id = Id,
            Name = Name,
            Description = Description,
            MasterVolume = MasterVolume,
            FallbackSoundId = FallbackSoundId,
            UpdatedUtc = UpdatedUtc,
            KeyAssignments = new Dictionary<string, KeyAssignment>(StringComparer.OrdinalIgnoreCase)
        };

        foreach (var (keyId, assignment) in KeyAssignments)
        {
            copy.KeyAssignments[keyId] = assignment.Clone();
        }

        return copy;
    }

    public KeyAssignment GetEffectiveAssignment(string keyId)
    {
        if (KeyAssignments.TryGetValue(keyId, out var explicitAssignment))
        {
            return explicitAssignment;
        }

        return new KeyAssignment
        {
            SoundId = FallbackSoundId,
            Volume = 80
        };
    }
}
