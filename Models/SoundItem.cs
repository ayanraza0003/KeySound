namespace KeySound.Models;

public sealed class SoundItem
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }
    public bool IsBuiltIn { get; set; }
    public DateTime AddedUtc { get; set; } = DateTime.UtcNow;

    public string DurationDisplay => DurationSeconds <= 0
        ? "0:00.00"
        : $"0:{DurationSeconds:00.00}";

    public SoundItem Clone() => new()
    {
        Id = Id,
        Name = Name,
        FileName = FileName,
        DurationSeconds = DurationSeconds,
        IsBuiltIn = IsBuiltIn,
        AddedUtc = AddedUtc
    };
}
