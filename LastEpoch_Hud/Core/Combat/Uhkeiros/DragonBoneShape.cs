using System;
using System.Collections.Generic;
using System.Numerics;

namespace LastEpoch_Hud.Scripts.Core.Uhkeiros;

/// <summary>
/// The shape of one small dragon bone, about one unit long, standing on y = 0: a curved tube with a knuckled root,
/// growth ridges, a groove down its length, weathered colouring and necrotic light in its cracks. The bone runs a
/// little below y = 0 so that no open end shows where it leaves the ground.
/// </summary>
public sealed class DragonBoneShape
{
    public const int Kinds = 3, Pieces = 4;

    /// <summary>
    /// One of the chunks a shattered bone comes apart into. Its points are measured from its own middle, so that it can
    /// tumble; put back at <see cref="Centre"/>, the chunks make up the whole bone again.
    /// </summary>
    public sealed class Piece
    {
        public Vector3 Centre;
        public Vector3[] Points;
        public int[] Triangles;

        /// <summary>Which point of the whole bone each one takes its colour from.</summary>
        public int[] Source;

        /// <summary>True for the points of a broken end, which show the inside of the bone.</summary>
        public bool[] Inside;
    }
    private const int Rings = 56, Sides = 24;
    private const float Root = -.12f;

    public readonly Vector3[] Points = new Vector3[(Rings + 1) * Sides];
    public readonly Vector3[] Normals = new Vector3[(Rings + 1) * Sides];
    public readonly int[] Triangles = new int[Rings * Sides * 6];
    private readonly Vector3[] surface = new Vector3[(Rings + 1) * Sides];
    private readonly float[] glow = new float[(Rings + 1) * Sides];

    /// <param name="kind">0 a curved rib, 1 a horn, 2 a broken limb bone with its joint uppermost.</param>
    public DragonBoneShape(int kind)
    {
        if (kind < 0 || kind >= Kinds) throw new ArgumentOutOfRangeException(nameof(kind));
        for (int ring = 0; ring <= Rings; ring++)
        {
            float t = Root + (1f - Root) * ring / Rings;
            float along = Math.Max(0f, t);
            var centre = Spine(kind, t);
            var ahead = Vector3.Normalize(Spine(kind, t + .01f) - Spine(kind, t - .01f));
            var side = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitZ));
            var front = Vector3.Cross(side, ahead);
            for (int s = 0; s < Sides; s++)
            {
                float angle = s * MathF.PI * 2f / Sides;
                float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                // Noise is read off the surface itself, so that it closes on itself around the bone.
                var at = new Vector3(cos * 2.2f, t * 9f, sin * 2.2f + kind * 7f);
                float rough = Noise(at * 1.7f) - .5f, pits = Noise(at * 4.3f);
                float radius = Thickness(kind, along, angle) * (1f + .22f * rough - .12f * MathF.Max(0f, pits - .62f) * 3f);
                // A groove runs down the front, the edges either side of it proud.
                float groove = MathF.Pow(MathF.Max(0f, -sin), 14f) * MathF.Sin(MathF.PI * Math.Min(1f, along * 1.15f));
                radius *= 1f - .24f * groove;
                int i = ring * Sides + s;
                var point = centre + side * (cos * radius) + front * (sin * radius * (kind == 0 ? .62f : .85f));
                if (kind == 2)
                {
                    // The joint: spread to two rounded heads with a notch between them.
                    float head = MathF.Exp(-MathF.Pow((along - .86f) / .11f, 2f)), over = point.X - centre.X;
                    float top = Math.Clamp((along - .8f) / .2f, 0f, 1f);
                    point.X += over * .75f * head;
                    point.Y += (.06f * MathF.Exp(-MathF.Pow((MathF.Abs(point.X - centre.X) - .1f) / .055f, 2f))
                        - .085f * MathF.Exp(-MathF.Pow((point.X - centre.X) / .04f, 2f))) * top;
                    point.Z = centre.Z + (point.Z - centre.Z) * (1f - .2f * head);
                }
                Points[i] = point;

                // Old ivory: browner towards the ground, blotched, dark in the pits and the groove.
                float stain = Noise(at * .9f + new Vector3(11f));
                var colour = Vector3.Lerp(new Vector3(.36f, .27f, .17f), new Vector3(.83f, .77f, .62f),
                    Math.Clamp(along * 1.9f + .12f, 0f, 1f));
                colour = Vector3.Lerp(colour, new Vector3(.42f, .33f, .2f), Math.Clamp((stain - .5f) * 2.4f, 0f, .8f));
                colour *= 1f - .45f * Math.Clamp((pits - .62f) * 4f, 0f, 1f) - .35f * groove + rough * .3f;
                surface[i] = colour;
                // Thin wandering cracks, lit from inside and strongest near the ground.
                float vein = MathF.Abs(Noise(new Vector3(cos * 1.6f, t * 6.5f, sin * 1.6f + kind * 3f)) - .5f);
                glow[i] = Math.Clamp(1f - vein / .024f, 0f, 1f) * Math.Clamp(1.15f - along * 1.3f, 0f, 1f);
            }
        }
        int k = 0;
        for (int ring = 0; ring < Rings; ring++)
            for (int s = 0; s < Sides; s++)
            {
                int a = ring * Sides + s, b = ring * Sides + (s + 1) % Sides, c = a + Sides, d = b + Sides;
                Triangles[k++] = a; Triangles[k++] = c; Triangles[k++] = b;
                Triangles[k++] = b; Triangles[k++] = c; Triangles[k++] = d;
            }
        for (int ring = 0; ring <= Rings; ring++)
            for (int s = 0; s < Sides; s++)
            {
                int i = ring * Sides + s;
                var up = Points[Math.Min(Rings, ring + 1) * Sides + s] - Points[Math.Max(0, ring - 1) * Sides + s];
                var round = Points[ring * Sides + (s + 1) % Sides] - Points[ring * Sides + (s + Sides - 1) % Sides];
                var normal = Vector3.Cross(up, round);
                var outward = Points[i] - Spine(kind, Root + (1f - Root) * ring / Rings);
                if (normal.LengthSquared() < 1e-12f) normal = outward.LengthSquared() > 1e-12f ? outward : Vector3.UnitY;
                if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
                Normals[i] = Vector3.Normalize(normal);
            }
    }

    /// <summary>
    /// The colour of every point under a light from <paramref name="light"/>, given in the bone's own axes. The light is
    /// painted into the points, so it must be worked out again for a bone turned another way.
    /// </summary>
    public Vector3[] Shade(Vector3 light)
    {
        light = Vector3.Normalize(light);
        var colours = new Vector3[Points.Length];
        for (int i = 0; i < colours.Length; i++)
        {
            float lit = Vector3.Dot(Normals[i], light);
            var colour = surface[i] * (.3f + .8f * MathF.Max(0f, lit));
            // A grave-green light comes back up off the ground.
            float low = Math.Clamp(1f - Points[i].Y * 2.2f, 0f, 1f);
            colour += new Vector3(.02f, .22f, .11f) * low * (.35f + .65f * MathF.Max(0f, -Normals[i].Y + .4f));
            colour = Vector3.Lerp(colour, new Vector3(.45f, 1f, .62f), glow[i]);
            colours[i] = Vector3.Clamp(colour, Vector3.Zero, Vector3.One);
        }
        return colours;
    }

    public Piece Break(int index)
    {
        if (index < 0 || index >= Pieces) throw new ArgumentOutOfRangeException(nameof(index));
        var points = new List<Vector3>();
        var source = new List<int>();
        var inside = new List<bool>();
        var triangles = new List<int>();
        var taken = new Dictionary<int, int>();
        int Take(int i)
        {
            if (taken.TryGetValue(i, out int already)) return already;
            taken[i] = points.Count;
            points.Add(Points[i]);
            source.Add(i);
            inside.Add(false);
            return points.Count - 1;
        }
        for (int ring = 0; ring < Rings; ring++)
            for (int s = 0; s < Sides; s++)
            {
                if (ring < Cut(index, s) || ring >= Cut(index + 1, s)) continue;
                for (int k = (ring * Sides + s) * 6, end = k + 6; k < end; k++) triangles.Add(Take(Triangles[k]));
            }
        // Close the broken ends: a fan from the middle of each, following its jagged edge.
        foreach (int cut in new[] { index, index + 1 })
        {
            if (cut == 0 || cut == Pieces) continue;
            var edge = new List<int>();
            for (int s = 0; s < Sides; s++)
            {
                edge.Add(Cut(cut, s) * Sides + s);
                edge.Add(Cut(cut, s) * Sides + (s + 1) % Sides);
            }
            var middle = Vector3.Zero;
            foreach (int i in edge) middle += Points[i];
            middle /= edge.Count;
            int hub = points.Count;
            points.Add(middle);
            source.Add(edge[0]);
            inside.Add(true);
            foreach (int i in edge)
            {
                points.Add(Points[i]);
                source.Add(i);
                inside.Add(true);
            }
            for (int e = 0; e < edge.Count; e++)
            {
                triangles.Add(hub);
                triangles.Add(hub + 1 + e);
                triangles.Add(hub + 1 + (e + 1) % edge.Count);
            }
        }
        var centre = Vector3.Zero;
        foreach (var point in points) centre += point;
        centre /= points.Count;
        var own = new Vector3[points.Count];
        for (int i = 0; i < own.Length; i++) own[i] = points[i] - centre;
        return new Piece
        {
            Centre = centre,
            Points = own,
            Triangles = triangles.ToArray(),
            Source = source.ToArray(),
            Inside = inside.ToArray(),
        };
    }

    // The ring at which break number “cut” crosses a side: a zigzag, so the ends come apart jagged.
    private static int Cut(int cut, int side)
    {
        if (cut <= 0) return 0;
        if (cut >= Pieces) return Rings;
        float along = cut == 1 ? .26f : cut == 2 ? .47f : .68f;
        int ring = (int)MathF.Round((along - Root) / (1f - Root) * Rings);
        return ring + ((side & 1) == 0 ? 3 : -3) + (int)MathF.Round((Hash(cut, side, 17) - .5f) * 3f);
    }

    // The line the bone follows.
    private static Vector3 Spine(int kind, float t)
    {
        float up = Math.Max(0f, t);
        return kind switch
        {
            0 => new Vector3(.62f * up * up - .08f * MathF.Sin(up * MathF.PI), t - .12f * up * up * up, 0f),
            1 => new Vector3(-.3f * MathF.Sin(up * MathF.PI * .8f) + .34f * up * up * up, t, .08f * MathF.Sin(up * 3f)),
            _ => new Vector3(.07f * MathF.Sin(up * MathF.PI * 1.2f), t * .86f, 0f),
        };
    }

    // How thick it is at each height, and round about there.
    private static float Thickness(int kind, float t, float angle)
    {
        float knuckle = MathF.Exp(-MathF.Pow((t - .06f) / .075f, 2f));
        float ridge = 1f + .07f * MathF.Pow(MathF.Max(0f, MathF.Sin(t * 46f)), 6f);
        if (kind == 0) return (.105f * MathF.Pow(1f - t, .55f) + .055f * knuckle) * ridge;
        if (kind == 1) return (.14f * MathF.Pow(1f - t, .9f) + .02f * knuckle) * (1f + (ridge - 1f) * 2.2f);
        // A shaft with a waist, swelling into the two rounded heads of a joint.
        float joint = MathF.Exp(-MathF.Pow((t - .86f) / .1f, 2f));
        float close = t < .9f ? 1f : MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow((t - .9f) / .1f, 2f)));
        return (.066f + .04f * knuckle + .062f * joint) * close;
    }

    private static float Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
            h = (h ^ (h >> 13)) * 1103515245u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    // Smooth value noise, 0 to 1.
    private static float Noise(Vector3 p)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        float fx = p.X - x, fy = p.Y - y, fz = p.Z - z;
        fx *= fx * (3f - 2f * fx);
        fy *= fy * (3f - 2f * fy);
        fz *= fz * (3f - 2f * fz);
        float Row(int dy, int dz) => Hash(x, y + dy, z + dz) * (1f - fx) + Hash(x + 1, y + dy, z + dz) * fx;
        float near = Row(0, 0) * (1f - fy) + Row(1, 0) * fy, far = Row(0, 1) * (1f - fy) + Row(1, 1) * fy;
        return near * (1f - fz) + far * fz;
    }
}
