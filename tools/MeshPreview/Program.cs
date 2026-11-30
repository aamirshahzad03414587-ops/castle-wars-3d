using System.Globalization;
using CastleWars.Simulation;

// Preview render of the same box recipes Unity instantiates.
// This is not the game, not a screenshot from Play Mode, and not a Unity capture.
var output = args.Length > 0 ? args[0] : "city-preview.ppm";
const int width = 1280;
const int height = 720;
var pixels = new byte[width * height * 3];
var depth = new float[width * height];
for (var i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;
for (var y = 0; y < height; y++)
{
    var t = y / (float)height;
    var r = (byte)(18 + (1f - t) * 40);
    var g = (byte)(22 + (1f - t) * 36);
    var b = (byte)(28 + (1f - t) * 30);
    for (var x = 0; x < width; x++)
    {
        var i = (y * width + x) * 3;
        pixels[i] = r;
        pixels[i + 1] = g;
        pixels[i + 2] = b;
    }
}

var eye = new Vec3(8f, 14f, -6f);
var target = new Vec3(18f, 1.2f, 16f);
var forward = (target - eye).Normalized();
var right = Vec3.Cross(forward, new Vec3(0f, 1f, 0f)).Normalized();
var up = Vec3.Cross(right, forward).Normalized();
const float fov = 0.85f;

(float x, float y, float z)? Project(Vec3 world)
{
    var rel = world - eye;
    var z = Vec3.Dot(rel, forward);
    if (z < 0.2f) return null;
    var x = Vec3.Dot(rel, right) / z / fov;
    var y = Vec3.Dot(rel, up) / z / fov;
    return ((x * 0.72f + 1f) * 0.5f * width, (1f - (y + 1f) * 0.5f) * height, z);
}

void Paint(int sx, int sy, float z, byte r, byte g, byte b)
{
    if (sx < 0 || sy < 0 || sx >= width || sy >= height) return;
    var index = sy * width + sx;
    if (z >= depth[index]) return;
    depth[index] = z;
    pixels[index * 3] = r;
    pixels[index * 3 + 1] = g;
    pixels[index * 3 + 2] = b;
}

void Triangle(Vec3 a, Vec3 b, Vec3 c, byte r, byte g, byte bl)
{
    var pa = Project(a);
    var pb = Project(b);
    var pc = Project(c);
    if (pa == null || pb == null || pc == null) return;
    var ax = pa.Value.x; var ay = pa.Value.y; var az = pa.Value.z;
    var bx = pb.Value.x; var by = pb.Value.y; var bz = pb.Value.z;
    var cx = pc.Value.x; var cy = pc.Value.y; var cz = pc.Value.z;
    var minX = (int)MathF.Max(0, MathF.Min(ax, MathF.Min(bx, cx)));
    var maxX = (int)MathF.Min(width - 1, MathF.Ceiling(MathF.Max(ax, MathF.Max(bx, cx))));
    var minY = (int)MathF.Max(0, MathF.Min(ay, MathF.Min(by, cy)));
    var maxY = (int)MathF.Min(height - 1, MathF.Ceiling(MathF.Max(ay, MathF.Max(by, cy))));
    var area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
    if (MathF.Abs(area) < 0.5f) return;
    for (var y = minY; y <= maxY; y++)
    {
        for (var x = minX; x <= maxX; x++)
        {
            var px = x + 0.5f;
            var py = y + 0.5f;
            var w0 = ((bx - px) * (cy - py) - (by - py) * (cx - px)) / area;
            var w1 = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) / area;
            var w2 = 1f - w0 - w1;
            if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
            Paint(x, y, w0 * az + w1 * bz + w2 * cz, r, g, bl);
        }
    }
}

void Box(Vec3 origin, MeshBox box)
{
    var cx = origin.X + box.X;
    var cy = origin.Y + box.Y + box.Height * 0.5f;
    var cz = origin.Z + box.Z;
    var hx = box.Width * 0.5f;
    var hy = box.Height * 0.5f;
    var hz = box.Depth * 0.5f;
    var corners = new[]
    {
        new Vec3(cx - hx, cy - hy, cz - hz), new Vec3(cx + hx, cy - hy, cz - hz),
        new Vec3(cx + hx, cy + hy, cz - hz), new Vec3(cx - hx, cy + hy, cz - hz),
        new Vec3(cx - hx, cy - hy, cz + hz), new Vec3(cx + hx, cy - hy, cz + hz),
        new Vec3(cx + hx, cy + hy, cz + hz), new Vec3(cx - hx, cy + hy, cz + hz)
    };
    int[,] faces = { { 0, 1, 2, 3 }, { 4, 5, 6, 7 }, { 0, 1, 5, 4 }, { 2, 3, 7, 6 }, { 1, 2, 6, 5 }, { 0, 3, 7, 4 } };
    var shade = new[] { 0.72f, 0.78f, 0.9f, 0.62f, 1f, 0.55f };
    for (var f = 0; f < 6; f++)
    {
        var cr = (byte)Math.Clamp(box.R * 255f * shade[f], 0, 255);
        var cg = (byte)Math.Clamp(box.G * 255f * shade[f], 0, 255);
        var cb = (byte)Math.Clamp(box.B * 255f * shade[f], 0, 255);
        Triangle(corners[faces[f, 0]], corners[faces[f, 1]], corners[faces[f, 2]], cr, cg, cb);
        Triangle(corners[faces[f, 0]], corners[faces[f, 2]], corners[faces[f, 3]], cr, cg, cb);
    }
}

void Hall(string kind, int stage, int footprintW, int footprintH, float x, float z)
{
    var origin = new Vec3(x, 0f, z);
    foreach (var box in MeshRecipes.Boxes(kind, stage, footprintW, footprintH)) Box(origin, box);
}

Triangle(new Vec3(0f, 0f, 0f), new Vec3(40f, 0f, 0f), new Vec3(40f, 0f, 36f), 72, 90, 54);
Triangle(new Vec3(0f, 0f, 0f), new Vec3(40f, 0f, 36f), new Vec3(0f, 0f, 36f), 64, 82, 48);

Hall("RoyalCastle", 1, 3, 3, 23f, 23f);
Hall("Farm", 1, 2, 2, 8f, 16f);
Hall("LumberMill", 2, 2, 2, 14f, 16f);
Hall("StoneQuarry", 1, 2, 2, 8f, 22f);
Hall("IronMine", 1, 2, 2, 30f, 14f);
Hall("GoldMine", 2, 2, 2, 30f, 20f);
Hall("Warehouse", 3, 2, 2, 16f, 10f);

using var stream = File.Create(output);
var header = System.Text.Encoding.ASCII.GetBytes("P6\n" + width.ToString(CultureInfo.InvariantCulture) + " " + height.ToString(CultureInfo.InvariantCulture) + "\n255\n");
stream.Write(header, 0, header.Length);
stream.Write(pixels, 0, pixels.Length);
Console.WriteLine("Wrote " + output + " from MeshRecipes. " + MeshRecipes.Label);

readonly record struct Vec3(float X, float Y, float Z)
{
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vec3 Cross(Vec3 a, Vec3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public float Length() => MathF.Sqrt(X * X + Y * Y + Z * Z);
    public Vec3 Normalized()
    {
        var length = Length();
        return length < 0.0001f ? this : new Vec3(X / length, Y / length, Z / length);
    }
    public static Vec3 Lerp(Vec3 a, Vec3 b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
}
