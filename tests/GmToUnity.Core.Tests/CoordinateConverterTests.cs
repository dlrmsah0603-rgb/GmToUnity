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
    public void GmsSpriteBboxToUnityCollider_CenteredFullSprite_ReturnsZeroOffsetAndScaledSize()
    {
        var (offsetX, offsetY, sizeX, sizeY) = CoordinateConverter.GmsSpriteBboxToUnityCollider(
            bboxLeft: 0,
            bboxRight: 31,
            bboxTop: 0,
            bboxBottom: 31,
            originX: 16f,
            originY: 16f,
            ppu: 32f);

        Assert.Equal(0f, offsetX, precision: 4);
        Assert.Equal(0f, offsetY, precision: 4);
        Assert.Equal(1.0f, sizeX, precision: 4);
        Assert.Equal(1.0f, sizeY, precision: 4);
    }

    [Theory]
    [InlineData(16f)]
    [InlineData(32f)]
    public void GmsSpriteBboxToUnityCollider_AsymmetricBboxAndCustomOrigin_FlipsYAndScalesByPpu(float ppu)
    {
        // Sprite 64x48, origin (20, 36), bbox inclusive L=8..R=55 (48px), T=6..B=45 (40px)
        // centerX = (8 + 55 + 1) / 2 = 32, centerY = (6 + 45 + 1) / 2 = 26
        // offsetX = (32 - 20) / ppu = 12 / ppu, offsetY = (36 - 26) / ppu = 10 / ppu
        var (offsetX, offsetY, sizeX, sizeY) = CoordinateConverter.GmsSpriteBboxToUnityCollider(
            bboxLeft: 8,
            bboxRight: 55,
            bboxTop: 6,
            bboxBottom: 45,
            originX: 20f,
            originY: 36f,
            ppu: ppu);

        Assert.Equal(12f / ppu, offsetX, precision: 4);
        Assert.Equal(10f / ppu, offsetY, precision: 4);
        Assert.Equal(48f / ppu, sizeX, precision: 4);
        Assert.Equal(40f / ppu, sizeY, precision: 4);
    }

    [Fact]
    public void GmsSpriteBboxToUnityCollider_InvertedBbox_ClampsToMinimumOnePixel()
    {
        var (_, _, sizeX, sizeY) = CoordinateConverter.GmsSpriteBboxToUnityCollider(
            bboxLeft: 20,
            bboxRight: 10,
            bboxTop: 15,
            bboxBottom: 5,
            originX: 0f,
            originY: 0f,
            ppu: 32f);

        Assert.Equal(1f / 32f, sizeX, precision: 4);
        Assert.Equal(1f / 32f, sizeY, precision: 4);
    }

    [Fact]
    public void GmsSpriteBboxToUnityCollider_ThrowsWhenPpuIsNotPositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CoordinateConverter.GmsSpriteBboxToUnityCollider(0, 15, 0, 15, 8f, 8f, 0f));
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
