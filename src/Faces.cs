using System.Numerics;

namespace SkyboxGenerator;

/// <summary>One exported cube face.</summary>
public sealed record Face(string File, string Label, string Note, Vector3 Forward, Vector3 Right, Vector3 Up);

public static class Faces
{
    // =====================================================================================
    //  FACE TABLE  -  the ONE place that defines face order and orientation.
    //
    //  Minecraft axes: +X east, +Y up, +Z south.
    //  For a pixel at (s, t), s from -1 (left) to +1 (right), t from -1 (bottom) to +1 (top),
    //  the direction is normalize(Forward + s * Right + t * Up).
    //
    //  To flip or turn a face, edit its Right / Up vectors here. Nothing else needs to change:
    //  the exporter, the test images and the self-test all read this table.
    // =====================================================================================
    public static readonly Face[] Table =
    {
        //        file           label    note                       forward             right               up
        new Face("panorama_0", "SOUTH", "front",                    new( 0,  0,  1), new(-1,  0,  0), new( 0,  1,  0)),
        new Face("panorama_1", "WEST",  "right",                    new(-1,  0,  0), new( 0,  0, -1), new( 0,  1,  0)),
        new Face("panorama_2", "NORTH", "back",                     new( 0,  0, -1), new( 1,  0,  0), new( 0,  1,  0)),
        new Face("panorama_3", "EAST",  "left",                     new( 1,  0,  0), new( 0,  0,  1), new( 0,  1,  0)),
        new Face("panorama_4", "UP",    "top edge faces north",     new( 0,  1,  0), new(-1,  0,  0), new( 0,  0, -1)),
        new Face("panorama_5", "DOWN",  "top edge faces south",     new( 0, -1,  0), new(-1,  0,  0), new( 0,  0,  1)),
    };
    // =====================================================================================

    public static Vector3 Direction(Face f, double s, double t) =>
        Vector3.Normalize(f.Forward + (float)s * f.Right + (float)t * f.Up);

    /// <summary>Which face a direction lands on, and where (s, t in -1..1).</summary>
    public static (int Face, double S, double T) Lookup(Vector3 d)
    {
        int best = 0;
        float bestDot = float.MinValue;
        for (int i = 0; i < Table.Length; i++)
        {
            float z = Vector3.Dot(d, Table[i].Forward);
            if (z > bestDot) { bestDot = z; best = i; }
        }
        var f = Table[best];
        return (best, Vector3.Dot(d, f.Right) / bestDot, Vector3.Dot(d, f.Up) / bestDot);
    }
}

/// <summary>Yaw/pitch to vectors. Yaw 0 = south (+Z), yaw 90 = west (-X), pitch + = up. Same as the game.</summary>
public static class Camera
{
    public static Vector3 Dir(double yawDeg, double pitchDeg)
    {
        double y = yawDeg * Math.PI / 180, p = pitchDeg * Math.PI / 180;
        return new Vector3((float)(-Math.Sin(y) * Math.Cos(p)), (float)Math.Sin(p), (float)(Math.Cos(y) * Math.Cos(p)));
    }

    public static void Basis(double yawDeg, double pitchDeg, out Vector3 forward, out Vector3 right, out Vector3 up)
    {
        double y = yawDeg * Math.PI / 180;
        forward = Dir(yawDeg, pitchDeg);
        right = new Vector3((float)-Math.Cos(y), 0, (float)-Math.Sin(y));
        up = Vector3.Normalize(Vector3.Cross(right, forward));
    }

    public static (double Yaw, double Pitch) ToYawPitch(Vector3 d)
    {
        double pitch = Math.Asin(Math.Clamp(d.Y, -1f, 1f)) * 180 / Math.PI;
        double yaw = Math.Atan2(-d.X, d.Z) * 180 / Math.PI;
        return (yaw, pitch);
    }
}
