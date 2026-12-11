using GmToUnity.Core.Models.Gms;
using GmToUnity.Core.Models.IR;

namespace GmToUnity.Core.Tests;

public class CoordinateConverterTests
{
    [Fact]
    public void GmsRoomToUnityPosition_ConvertsBottomLeftOriginWithPpu()
    {
        var (unityX, unityY) = CoordinateConverter.GmsRoomToUnityPosition(
            gmsX: 128f,
            gmsY: 384f,
            roomHeight: 480f,
            ppu: 32f);

        Assert.Equal(4.0f, unityX, precision: 4);
        Assert.Equal(3.0f, unityY, precision: 4);
    }

    [Fact]
    public void GmsRoomToUnityPosition_ThrowsWhenPpuIsNotPositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CoordinateConverter.GmsRoomToUnityPosition(0f, 0f, 480f, 0f));
    }

    [Fact]
    public void GmsSpriteOriginToUnityPivot_FlipsYAxisToBottomLeft()
    {
        var (pivotX, pivotY) = CoordinateConverter.GmsSpriteOriginToUnityPivot(16f, 8f, 32, 32);

        Assert.Equal(0.5f, pivotX, precision: 4);
        Assert.Equal(0.75f, pivotY, precision: 4);
    }

    [Fact]
    public void ResolveSpriteOrigin_PrefersSequenceOverLegacyXOrig()
    {
        var sprite = new GmsSprite
        {
            Width = 32,
            Height = 32,
            XOrig = 0f,
            YOrig = 0f,
            Sequence = new GmsSpriteSequence
            {
                XOrigin = 16f,
                YOrigin = 16f
            }
        };

        var (x, y) = CoordinateConverter.ResolveSpriteOrigin(sprite);

        Assert.Equal(16f, x);
        Assert.Equal(16f, y);
    }

    [Fact]
    public void GmsDepthToSortingOrder_NegatesDepth()
    {
        Assert.Equal(-100, CoordinateConverter.GmsDepthToSortingOrder(100));
        Assert.Equal(50, CoordinateConverter.GmsDepthToSortingOrder(-50));
    }

    [Fact]
    public void GmsAbgrToRgba_UnpacksBytesCorrectly()
    {
        // ABGR = 0x80_11_22_FF -> R=0xFF, G=0x22, B=0x11, A=0x80
        var rgba = CoordinateConverter.GmsAbgrToRgba(0x801122FF);

        Assert.Equal("#FF221180", rgba.Hex);
        Assert.Equal(1.0f, rgba.R, precision: 3);
        Assert.Equal(0x22 / 255f, rgba.G, precision: 3);
        Assert.Equal(0x11 / 255f, rgba.B, precision: 3);
        Assert.Equal(0x80 / 255f, rgba.A, precision: 3);
    }

    [Theory]
    [InlineData("obj_player", "ObjPlayer")]
    [InlineData("obj_enemy_boss_01", "ObjEnemyBoss01")]
    [InlineData("123_start", "_123Start")]
    [InlineData("", "UnnamedResource")]
    public void ToPascalCaseIdentifier_FormatsValidCSharpIdentifiers(string input, string expected)
    {
        Assert.Equal(expected, CoordinateConverter.ToPascalCaseIdentifier(input));
    }
}
