using KeySound.Models;

namespace KeySound.Tests;

public sealed class KeyCatalogTests
{
    [Fact]
    public void AllKeys_HaveUniqueIds_AndStandardAnsi104Count()
    {
        Assert.Equal(104, KeyCatalog.AllKeys.Count);
        var uniqueIds = KeyCatalog.AllKeys.Select(k => k.KeyId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(104, uniqueIds.Count);
    }

    [Fact]
    public void MainRows_1Through5_SumToExactly15Units()
    {
        for (var row = 1; row <= 5; row++)
        {
            var sum = KeyCatalog.AllKeys
                .Where(k => k.Section == KeySection.Main && k.Row == row)
                .Sum(k => k.Units);
            Assert.Equal(15.0, sum, precision: 4);
        }
    }

    [Theory]
    [InlineData(0x0Du, 0x1Cu, 0x00u, "Enter")]
    [InlineData(0x0Du, 0x1Cu, 0x01u, "NumpadEnter")]
    [InlineData(0xA0u, 0x2Au, 0x00u, "LeftShift")]
    [InlineData(0xA1u, 0x36u, 0x01u, "RightShift")]
    [InlineData(0xA1u, 0x36u, 0x00u, "RightShift")]
    [InlineData(0xA2u, 0x1Du, 0x00u, "LeftCtrl")]
    [InlineData(0xA3u, 0x1Du, 0x01u, "RightCtrl")]
    [InlineData(0xA4u, 0x38u, 0x00u, "LeftAlt")]
    [InlineData(0xA5u, 0x38u, 0x01u, "RightAlt")]
    [InlineData(0x31u, 0x02u, 0x00u, "D1")]
    [InlineData(0x61u, 0x4Fu, 0x00u, "Numpad1")]
    [InlineData(0x25u, 0x4Bu, 0x01u, "ArrowLeft")]
    [InlineData(0x25u, 0x4Bu, 0x00u, "Numpad4")]
    [InlineData(0x2Du, 0x52u, 0x01u, "Insert")]
    [InlineData(0x2Du, 0x52u, 0x00u, "Numpad0")]
    public void ResolveKeyId_DistinguishesExtendedAndNumpadKeys(uint vk, uint scan, uint flags, string expectedKeyId)
    {
        var resolved = KeyCatalog.ResolveKeyId(vk, scan, flags);
        Assert.Equal(expectedKeyId, resolved);
    }

    [Fact]
    public void KeyboardEventTracker_TracksRepeatsAndModifiers()
    {
        var tracker = new KeyboardEventTracker();

        var ctrlDown = tracker.Process(0xA2, 0x1D, 0, isKeyUp: false);
        Assert.False(ctrlDown.IsRepeat);
        Assert.True(ctrlDown.CtrlDown);

        var aDown = tracker.Process(0x41, 0x1E, 0, isKeyUp: false);
        Assert.False(aDown.IsRepeat);
        Assert.True(aDown.CtrlDown);
        Assert.Equal("A", aDown.KeyId);

        var aRepeat = tracker.Process(0x41, 0x1E, 0, isKeyUp: false);
        Assert.True(aRepeat.IsRepeat);

        var aUp = tracker.Process(0x41, 0x1E, 0, isKeyUp: true);
        Assert.True(aUp.IsKeyUp);

        var aDownAgain = tracker.Process(0x41, 0x1E, 0, isKeyUp: false);
        Assert.False(aDownAgain.IsRepeat);
    }
}
