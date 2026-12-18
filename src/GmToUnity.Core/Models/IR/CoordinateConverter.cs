using System.Text;
using GmToUnity.Core.Models.Gms;

namespace GmToUnity.Core.Models.IR;

/// <summary>
/// Pure deterministic math helpers for converting GMS2 coordinates, pivots, depths, colors, and names to Unity conventions.
/// </summary>
public static class CoordinateConverter
{
    /// <summary>
    /// Converts GMS2 room coordinates (top-left origin, Y-Down) to Unity world coordinates (bottom-left origin, Y-Up) in world units.
    /// </summary>
    public static (float UnityX, float UnityY) GmsRoomToUnityPosition(float gmsX, float gmsY, float roomHeight, float ppu)
    {
        if (ppu <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(ppu), "PixelsPerUnit must be greater than zero.");
        }

        var unityX = gmsX / ppu;
        var unityY = (roomHeight - gmsY) / ppu;
        return (unityX, unityY);
    }

    /// <summary>
    /// Converts a GMS2 sprite origin (top-left pixel offset) to a normalized Unity pivot (bottom-left [0..1]).
    /// </summary>
    public static (float PivotX, float PivotY) GmsSpriteOriginToUnityPivot(float xOrigin, float yOrigin, int width, int height)
    {
        var pivotX = width > 0 ? xOrigin / width : 0.5f;
        var pivotY = height > 0 ? 1f - (yOrigin / height) : 0.5f;
        return (pivotX, pivotY);
    }

    /// <summary>
    /// Converts GMS2 inclusive pixel bounding box (top-left Y-Down) relative to sprite origin
    /// into Unity BoxCollider2D offset and size in world units (Y-Up).
    /// </summary>
    public static (float OffsetX, float OffsetY, float SizeX, float SizeY) GmsSpriteBboxToUnityCollider(
        int bboxLeft,
        int bboxRight,
        int bboxTop,
        int bboxBottom,
        float originX,
        float originY,
        float ppu)
    {
        if (ppu <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(ppu), "PixelsPerUnit must be greater than zero.");
        }

        var clampedRight = Math.Max(bboxLeft, bboxRight);
        var clampedBottom = Math.Max(bboxTop, bboxBottom);
        var widthPx = clampedRight - bboxLeft + 1;
        var heightPx = clampedBottom - bboxTop + 1;
        var centerX = (bboxLeft + clampedRight + 1) * 0.5f;
        var centerY = (bboxTop + clampedBottom + 1) * 0.5f;

        var sizeX = widthPx / ppu;
        var sizeY = heightPx / ppu;
        var offsetX = (centerX - originX) / ppu;
        var offsetY = (originY - centerY) / ppu;
        return (offsetX, offsetY, sizeX, sizeY);
    }

    /// <summary>
    /// Resolves effective pixel origin (xOrigin, yOrigin) from GMS 2.3 (xorig/yorig) or 2024+ (sequence.xorigin/yorigin) or Origin enum.
    /// </summary>
    public static (float XOrigin, float YOrigin) ResolveSpriteOrigin(GmsSprite sprite)
    {
        if (sprite.Sequence?.XOrigin is float seqX && sprite.Sequence?.YOrigin is float seqY)
        {
            return (seqX, seqY);
        }

        if (sprite.XOrig is float xOrig && sprite.YOrig is float yOrig)
        {
            return (xOrig, yOrig);
        }

        // GMS2 Origin presets: 0=TopLeft, 1=TopCenter, 2=TopRight, 3=MiddleLeft, 4=MiddleCenter, 5=MiddleRight, 6=BottomLeft, 7=BottomCenter, 8=BottomRight
        var w = (float)sprite.Width;
        var h = (float)sprite.Height;
        return sprite.Origin switch
        {
            0 => (0f, 0f),
            1 => (w * 0.5f, 0f),
            2 => (w, 0f),
            3 => (0f, h * 0.5f),
            4 => (w * 0.5f, h * 0.5f),
            5 => (w, h * 0.5f),
            6 => (0f, h),
            7 => (w * 0.5f, h),
            8 => (w, h),
            _ => (0f, 0f)
        };
    }

    /// <summary>
    /// GMS2 renders lower depth values in front; Unity renders higher sortingOrder values in front.
    /// </summary>
    public static int GmsDepthToSortingOrder(int depth) => -depth;

    /// <summary>
    /// Converts GMS2 packed ABGR uint color (0xAABBGGRR) to normalized RGBA components.
    /// </summary>
    public static ColorRgbaIr GmsAbgrToRgba(uint abgr)
    {
        var r = (abgr & 0xFF) / 255f;
        var g = ((abgr >> 8) & 0xFF) / 255f;
        var b = ((abgr >> 16) & 0xFF) / 255f;
        var a = ((abgr >> 24) & 0xFF) / 255f;

        var rByte = (byte)(abgr & 0xFF);
        var gByte = (byte)((abgr >> 8) & 0xFF);
        var bByte = (byte)((abgr >> 16) & 0xFF);
        var aByte = (byte)((abgr >> 24) & 0xFF);

        return new ColorRgbaIr
        {
            R = r,
            G = g,
            B = b,
            A = a,
            Hex = $"#{rByte:X2}{gByte:X2}{bByte:X2}{aByte:X2}"
        };
    }

    /// <summary>
    /// Converts a GMS2 snake_case or mixed resource name (e.g. "obj_player_boss") into a valid C# PascalCase identifier ("ObjPlayerBoss").
    /// </summary>
    public static string ToPascalCaseIdentifier(string gmsName)
    {
        if (string.IsNullOrWhiteSpace(gmsName))
        {
            return "UnnamedResource";
        }

        var sb = new StringBuilder(gmsName.Length);
        var upperNext = true;

        foreach (var ch in gmsName)
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (sb.Length == 0 && char.IsDigit(ch))
                {
                    sb.Append('_');
                }

                sb.Append(upperNext ? char.ToUpperInvariant(ch) : ch);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
        }

        return sb.Length == 0 ? "UnnamedResource" : sb.ToString();
    }
}

public sealed class ColorRgbaIr
{
    public float R { get; set; } = 1f;
    public float G { get; set; } = 1f;
    public float B { get; set; } = 1f;
    public float A { get; set; } = 1f;
    public string Hex { get; set; } = "#FFFFFFFF";
}
