namespace DeChe.Core.Models;

public readonly record struct SimVec3(float X, float Y, float Z)
{
    public static readonly SimVec3 Zero = new(0f, 0f, 0f);

    public static SimVec3 operator +(SimVec3 a, SimVec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static SimVec3 operator -(SimVec3 a, SimVec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static SimVec3 operator *(SimVec3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);

    public float LengthXZ() => MathF.Sqrt(X * X + Z * Z);

    public static float DistanceXZ(SimVec3 a, SimVec3 b) => (b - a).LengthXZ();
}
