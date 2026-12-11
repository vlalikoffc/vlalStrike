using System.Numerics;
using VlalStrike.Server;

namespace VlalStrike.Tests;

internal static class BvhRaycastTests
{
    public static void Register()
    {
        Program.AddTest(("raycast: axis-parallel rays on BVH bounds remain valid and distances are metres", AxisParallelBoundaryAndDistance));
        Program.AddTest(("raycast: malformed and zero-length rays fail closed", InvalidRayInputs));
        Program.AddTest(("raycast: primitive-only maps still test their colliders", PrimitiveOnlyMap));
        Program.AddTest(("raycast: rotated non-uniformly scaled box reports world-space distance", RotatedNonUniformBox));
        Program.AddTest(("collision: player ray tests reject malformed rays and invalid capsules", PlayerRayInputValidation));
    }

    private static Bvh MakeBoundaryTriangle()
    {
        Tri tri = new()
        {
            A = new Vector3(0f, -1f, 5f),
            B = new Vector3(2f, -1f, 5f),
            C = new Vector3(0f, 1f, 5f),
            Normal = Vector3.UnitZ,
            Min = new Vector3(0f, -1f, 5f),
            Max = new Vector3(2f, 1f, 5f)
        };
        return new Bvh(new[] { tri });
    }

    private static void AxisParallelBoundaryAndDistance()
    {
        Bvh bvh = MakeBoundaryTriangle();
        // X is parallel to the ray and the origin is exactly on the BVH's
        // minimum-X face. The old reciprocal slab test formed 0 * infinity.
        Check.True(bvh.Raycast(Vector3.Zero, new Vector3(0f, 0f, 4f), 10f,
            out float distance, out _), "axis-parallel boundary ray should hit");
        Check.Near(5f, distance, 1e-4f, "non-unit direction must still report metres");
    }


    private static void PrimitiveOnlyMap()
    {
        Shape box = new()
        {
            Type = ShapeType.Box,
            Matrix = Matrix4x4.Identity,
            Inverse = Matrix4x4.Identity,
            Center = Vector3.Zero,
            Size = new Vector3(2f, 2f, 2f),
            Min = new Vector3(-1f, -1f, -1f),
            Max = new Vector3(1f, 1f, 1f)
        };
        Bvh bvh = new(Array.Empty<Tri>(), new[] { box });
        Check.True(bvh.Raycast(new Vector3(0f, 0f, -5f), Vector3.UnitZ, 10f,
            out float distance, out _), "primitive-only BVH should hit its box collider");
        Check.Near(4f, distance, 1e-4f, "box collider distance");
    }


    private static void RotatedNonUniformBox()
    {
        Matrix4x4 matrix = Matrix4x4.CreateScale(2f, 1f, 0.5f) *
            Matrix4x4.CreateRotationY(MathF.PI / 4f) *
            Matrix4x4.CreateTranslation(3f, 2f, 5f);
        Check.True(Matrix4x4.Invert(matrix, out Matrix4x4 inverse), "test transform is invertible");
        Shape box = new()
        {
            Type = ShapeType.Box,
            Matrix = matrix,
            Inverse = inverse,
            Center = Vector3.Zero,
            Size = new Vector3(2f),
            Min = new Vector3(float.MaxValue),
            Max = new Vector3(float.MinValue)
        };
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new(
                (i & 1) == 0 ? -1f : 1f,
                (i & 2) == 0 ? -1f : 1f,
                (i & 4) == 0 ? -1f : 1f);
            Vector3 world = Vector3.Transform(corner, matrix);
            box.Min = Vector3.Min(box.Min, world);
            box.Max = Vector3.Max(box.Max, world);
        }

        Vector3 origin = Vector3.Transform(new Vector3(0f, 0f, -3f), matrix);
        Vector3 direction = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, matrix));
        Bvh bvh = new(Array.Empty<Tri>(), new[] { box });
        Check.True(bvh.Raycast(origin, direction, 5f, out float distance, out _),
            "ray along rotated local Z should hit the transformed box");
        Check.Near(1f, distance, 1e-4f,
            "distance from local z=-3 to the local z=-1 face under 0.5 Z scale is one world metre");
    }

    private static void PlayerRayInputValidation()
    {
        var target = new[] { (Id: 7, Feet: new Vector3(0f, 0f, 5f), Radius: 0.35f, Height: 1.8f) };
        Check.True(Collision.RayPlayers(new Vector3(0f, 0.35f, 0f), new Vector3(0f, 0f, 5f), 10f,
            target, out int id, out float distance, out _), "non-unit player ray should hit");
        Check.Eq(7, id, "hit target id");
        Check.Near(4.65f, distance, 1e-3f, "player ray distance is metres");

        Check.True(!Collision.RayPlayers(Vector3.Zero, new Vector3(float.NaN, 0f, 1f), 10f,
            target, out _, out _, out _), "NaN direction must not produce a player hit");
        Check.True(!Collision.RayPlayers(Vector3.Zero, Vector3.Zero, 10f,
            target, out _, out _, out _), "zero direction must not produce a player hit");
        var malformed = new[] { (Id: 8, Feet: new Vector3(float.NaN, 0f, 5f), Radius: 0.35f, Height: 1.8f) };
        Check.True(!Collision.RayPlayers(Vector3.Zero, Vector3.UnitZ, 10f,
            malformed, out _, out _, out _), "non-finite player capsule must be skipped");
    }

    private static void InvalidRayInputs()
    {
        Bvh bvh = MakeBoundaryTriangle();
        Check.True(!bvh.Raycast(new Vector3(float.NaN, 0f, 0f), Vector3.UnitZ, 10f,
            out _, out _), "non-finite origin must be rejected");
        Check.True(!bvh.Raycast(Vector3.Zero, new Vector3(float.PositiveInfinity, 0f, 1f), 10f,
            out _, out _), "non-finite direction must be rejected");
        Check.True(!bvh.Raycast(Vector3.Zero, Vector3.Zero, 10f,
            out _, out _), "zero direction must be rejected");
        Check.True(!bvh.Raycast(Vector3.Zero, Vector3.UnitZ, float.NaN,
            out _, out _), "non-finite distance must be rejected");
        Check.True(!bvh.Raycast(Vector3.Zero, Vector3.UnitZ, -1f,
            out _, out _), "negative distance must be rejected");
    }
}
