using System.IO.Compression;
using System.Numerics;
using System.Text;
using VlalStrike.Server;

namespace VlalStrike.Tests;

internal static class MapGeometryTests
{
    public static void Register()
    {
        Program.AddTest(("map geometry: valid primitive collider loads with finite bounds", ValidBoxLoads));
        Program.AddTest(("map geometry: singular transforms are rejected instead of becoming identity", SingularTransformRejected));
        Program.AddTest(("map geometry: invalid primitive dimensions are rejected", InvalidDimensionsRejected));
        Program.AddTest(("map geometry: mesh indices outside the vertex array are rejected", InvalidMeshIndicesRejected));
        Program.AddTest(("map geometry: non-finite physics metadata is rejected", InvalidPhysicsMetadataRejected));
    }

    private static void ValidBoxLoads()
    {
        string path = WriteFixture("valid-box", ShapeType.Box, Matrix4x4.Identity,
            bw => { WriteVec3(bw, Vector3.Zero); WriteVec3(bw, new Vector3(2f)); });
        MapGeometry geometry = MapGeometry.TryLoad(path)!;
        Check.Eq(1, geometry.Shapes.Length, "one shape loaded");
        Check.True(float.IsFinite(geometry.Shapes[0].Min.X) && float.IsFinite(geometry.Shapes[0].Max.Z),
            "collider bounds must be finite");
        Check.Near(-1f, geometry.Shapes[0].Min.X, 1e-5f, "box min X");
        Check.Near(1f, geometry.Shapes[0].Max.Z, 1e-5f, "box max Z");
    }

    private static void SingularTransformRejected()
    {
        Matrix4x4 singular = Matrix4x4.Identity;
        singular.M11 = 0f;
        string path = WriteFixture("singular", ShapeType.Box, singular,
            bw => { WriteVec3(bw, Vector3.Zero); WriteVec3(bw, new Vector3(2f)); });
        Check.True(ThrowsInvalidData(path), "singular collider transform must reject the map");
    }

    private static void InvalidDimensionsRejected()
    {
        string path = WriteFixture("invalid-box", ShapeType.Box, Matrix4x4.Identity,
            bw => { WriteVec3(bw, Vector3.Zero); WriteVec3(bw, new Vector3(2f, float.NaN, 2f)); });
        Check.True(ThrowsInvalidData(path), "non-finite box dimensions must reject the map");
    }

    private static void InvalidMeshIndicesRejected()
    {
        string path = WriteFixture("bad-indices", ShapeType.Mesh, Matrix4x4.Identity, bw =>
        {
            bw.Write(3);
            WriteVec3(bw, Vector3.Zero);
            WriteVec3(bw, Vector3.UnitX);
            WriteVec3(bw, Vector3.UnitY);
            bw.Write(3);
            bw.Write(0); bw.Write(1); bw.Write(3);
        });
        Check.True(ThrowsInvalidData(path), "out-of-range mesh index must reject the map");
    }

    private static void InvalidPhysicsMetadataRejected()
    {
        string path = WriteFixture("invalid-gravity", ShapeType.Box, Matrix4x4.Identity,
            bw => { WriteVec3(bw, Vector3.Zero); WriteVec3(bw, new Vector3(2f)); },
            invalidGravity: true);
        Check.True(ThrowsInvalidData(path), "non-finite gravity must reject the map");
    }

    private static bool ThrowsInvalidData(string path)
    {
        try { MapGeometry.TryLoad(path); return false; }
        catch (InvalidDataException) { return true; }
    }

    private static string WriteFixture(string name, ShapeType type, Matrix4x4 matrix,
        Action<BinaryWriter> writeShape, bool invalidGravity = false)
    {
        string path = Path.Combine(Program.TempRoot, name + ".geom");
        using (MemoryStream compressed = new())
        {
            using (DeflateStream deflate = new(compressed, CompressionLevel.Optimal, true))
            using (BinaryWriter bw = new(deflate, Encoding.UTF8, true))
            {
                bw.Write(Encoding.ASCII.GetBytes(MapGeometry.Magic));
                bw.Write(MapGeometry.FormatVersion);
                bw.Write("Test"); bw.Write("Others"); bw.Write("default"); bw.Write("fixture");
                WriteVec3(bw, invalidGravity
                    ? new Vector3(float.NaN, -9.81f, 0f)
                    : new Vector3(0f, -9.81f, 0f));
                bw.Write(0.01f);
                bw.Write(6);
                bw.Write(1f / 30f);
                bw.Write((byte)0); // QueriesHitTriggers
                bw.Write((byte)1); // QueriesHitBackfaces
                for (int i = 0; i < 32 * 32; i++) bw.Write((byte)1);
                WriteVec3(bw, new Vector3(-10f));
                WriteVec3(bw, new Vector3(10f));
                bw.Write((uint)1); // collider count
                bw.Write((byte)type);
                bw.Write((byte)2); // static collider
                bw.Write(0); // layer
                bw.Write("fixture/collider");
                WriteMatrix(bw, matrix);
                writeShape(bw);
                bw.Write((byte)0); // no material
                bw.Write((uint)(type == ShapeType.Mesh ? 1 : 0));
            }
            File.WriteAllBytes(path, compressed.ToArray());
        }
        return path;
    }

    private static void WriteVec3(BinaryWriter bw, Vector3 v)
    {
        bw.Write(v.X); bw.Write(v.Y); bw.Write(v.Z);
    }

    private static void WriteMatrix(BinaryWriter bw, Matrix4x4 m)
    {
        // MapGeometry reads Unity's row-major 16-float matrix then transposes it.
        bw.Write(m.M11); bw.Write(m.M12); bw.Write(m.M13); bw.Write(m.M14);
        bw.Write(m.M21); bw.Write(m.M22); bw.Write(m.M23); bw.Write(m.M24);
        bw.Write(m.M31); bw.Write(m.M32); bw.Write(m.M33); bw.Write(m.M34);
        bw.Write(m.M41); bw.Write(m.M42); bw.Write(m.M43); bw.Write(m.M44);
    }
}
