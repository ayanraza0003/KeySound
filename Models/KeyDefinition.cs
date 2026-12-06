namespace KeySound.Models;

public enum KeySection
{
    Main,
    Navigation,
    Numpad
}

public sealed record KeyDefinition(
    string KeyId,
    string Label,
    string DisplayName,
    uint VirtualKey,
    bool IsExtended,
    KeySection Section,
    int Row,
    int Column,
    double Units = 1.0,
    int ColumnSpan = 1,
    int RowSpan = 1);
