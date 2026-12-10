using System.Collections.Generic;
using UnityEngine;


// Meshes built in code, so the bodies, the stand and the wheel need no mesh assets and no colliders (CreatePrimitive
// adds one, and Strip Engine Code then needs link.xml entries). Unity local frame: symmetry axis = y, as Unity's own
// primitives; unit sizes (cylinder radius 0.5, height 2 like Unity's; sphere radius 0.5; box 1), scaled by the views.
// Cached: each kind is built once per run.
public static class ProceduralMeshes {
    private static Mesh cylinder, sphere, box, disc, ring, quad, cone;
    private static readonly Dictionary<string, Mesh> tubes = new Dictionary<string, Mesh>();
    private static readonly Dictionary<string, Mesh> tori = new Dictionary<string, Mesh>();

    // radius 0.5, y from −1 to 1 (Unity's cylinder), 64 sides, smooth sides, flat caps
    public static Mesh Cylinder => cylinder ??= BuildTube(0f, 0.5f, 2f, 64, "Cylinder");

    // radius 0.5, 48 × 24
    public static Mesh Sphere => sphere ??= BuildSphere(48, 24);

    public static Mesh Box => box ??= BuildBox();

    // flat disc of radius 0.5 in the x–y plane, facing −z (towards an orthographic camera looking along +z)
    public static Mesh Disc => disc ??= BuildDisc(0f, 0.5f, 24, "Disc");

    // flat ring, outer radius 0.5, inner 0.32, facing −z (hollow plot points)
    public static Mesh Ring => ring ??= BuildDisc(0.32f, 0.5f, 24, "Ring");

    // unit quad in the x–y plane, centred, facing −z
    public static Mesh Quad => quad ??= BuildQuad();

    // unit cone along +y, base radius 0.5 at y = 0, tip at y = 1 (arrow heads)
    public static Mesh Cone => cone ??= BuildCone(32);

    // a tube of outer radius 0.5 and height 2 (scaled like the cylinder), inner radius as a fraction of the outer
    public static Mesh Tube(float innerFraction) {
        string key = innerFraction.ToString("0.000");
        if (!tubes.TryGetValue(key, out Mesh m)) {
            m = BuildTube(0.5f * innerFraction, 0.5f, 2f, 64, "Tube " + key);
            tubes[key] = m;
        }
        return m;
    }

    // a torus in the x–z plane (axis y), major radius 0.5, minor radius as a fraction of 0.5
    public static Mesh Torus(float minorFraction) {
        string key = minorFraction.ToString("0.000");
        if (!tori.TryGetValue(key, out Mesh m)) {
            m = BuildTorus(0.5f, 0.5f * minorFraction, 64, 16);
            tori[key] = m;
        }
        return m;
    }


    // ---- builders ----

    private static Mesh BuildTube(float ri, float ro, float h, int seg, string name) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        float y0 = -h / 2, y1 = h / 2;

        void Side(float r, bool outward) {
            int start = v.Count;
            for (int i = 0; i <= seg; i++) {
                float a = 2 * Mathf.PI * i / seg;
                var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(new Vector3(r * radial.x, y0, r * radial.z));
                v.Add(new Vector3(r * radial.x, y1, r * radial.z));
                n.Add(outward ? radial : -radial);
                n.Add(outward ? radial : -radial);
            }
            for (int i = 0; i < seg; i++) {
                int b = start + 2 * i;
                if (outward) t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                else t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
        }

        // flat annulus (or full disc if ri = 0) at height y, normal ±y
        void Cap(float y, bool up) {
            var normal = up ? Vector3.up : Vector3.down;
            int start = v.Count;
            for (int i = 0; i <= seg; i++) {
                float a = 2 * Mathf.PI * i / seg;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(ri * c, y, ri * s));
                v.Add(new Vector3(ro * c, y, ro * s));
                n.Add(normal);
                n.Add(normal);
            }
            for (int i = 0; i < seg; i++) {
                int b = start + 2 * i;                  // inner_i, outer_i, inner_i+1, outer_i+1
                if (up) t.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
                else t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
            }
        }

        Side(ro, true);
        if (ri > 0) Side(ri, false);
        Cap(y1, true);
        Cap(y0, false);
        return Finish(name, v, n, t);
    }

    private static Mesh BuildSphere(int lon, int lat) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        for (int j = 0; j <= lat; j++) {
            float th = Mathf.PI * j / lat;
            for (int i = 0; i <= lon; i++) {
                float ph = 2 * Mathf.PI * i / lon;
                var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                v.Add(0.5f * d);
                n.Add(d);
            }
        }
        for (int j = 0; j < lat; j++) {
            for (int i = 0; i < lon; i++) {
                int a = j * (lon + 1) + i, b = a + lon + 1;
                t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        }
        return Finish("Sphere", v, n, t);
    }

    private static Mesh BuildBox() {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 normal in normals) {
            Vector3 u = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(normal, u);
            int s = v.Count;
            v.Add(0.5f * (normal - u - w));
            v.Add(0.5f * (normal + u - w));
            v.Add(0.5f * (normal + u + w));
            v.Add(0.5f * (normal - u + w));
            for (int k = 0; k < 4; k++) n.Add(normal);
            t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }
        return Finish("Box", v, n, t);
    }

    private static Mesh BuildDisc(float ri, float ro, int seg, string name) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        if (ri <= 0) {
            v.Add(Vector3.zero);
            n.Add(Vector3.back);
            for (int i = 0; i <= seg; i++) {
                float a = 2 * Mathf.PI * i / seg;
                v.Add(new Vector3(ro * Mathf.Cos(a), ro * Mathf.Sin(a), 0));
                n.Add(Vector3.back);
            }
            for (int i = 0; i < seg; i++) t.AddRange(new[] { 0, i + 2, i + 1 });
        } else {
            for (int i = 0; i <= seg; i++) {
                float a = 2 * Mathf.PI * i / seg;
                v.Add(new Vector3(ri * Mathf.Cos(a), ri * Mathf.Sin(a), 0));
                v.Add(new Vector3(ro * Mathf.Cos(a), ro * Mathf.Sin(a), 0));
                n.Add(Vector3.back);
                n.Add(Vector3.back);
            }
            for (int i = 0; i < seg; i++) {
                int b = 2 * i;
                t.AddRange(new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
            }
        }
        return Finish(name, v, n, t);
    }

    private static Mesh BuildQuad() {
        var v = new List<Vector3> { new(-0.5f, -0.5f, 0), new(0.5f, -0.5f, 0), new(0.5f, 0.5f, 0), new(-0.5f, 0.5f, 0) };
        var n = new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        var t = new List<int> { 0, 2, 1, 0, 3, 2 };
        return Finish("Quad", v, n, t);
    }

    private static Mesh BuildCone(int seg) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        var tip = new Vector3(0, 1, 0);
        for (int i = 0; i < seg; i++) {
            float a0 = 2 * Mathf.PI * i / seg, a1 = 2 * Mathf.PI * (i + 1) / seg;
            var p0 = new Vector3(0.5f * Mathf.Cos(a0), 0, 0.5f * Mathf.Sin(a0));
            var p1 = new Vector3(0.5f * Mathf.Cos(a1), 0, 0.5f * Mathf.Sin(a1));
            int s = v.Count;
            v.Add(p0); v.Add(tip); v.Add(p1);
            var n0 = new Vector3(Mathf.Cos(a0), 0.5f, Mathf.Sin(a0)).normalized;
            var n1 = new Vector3(Mathf.Cos(a1), 0.5f, Mathf.Sin(a1)).normalized;
            n.Add(n0); n.Add((n0 + n1).normalized); n.Add(n1);
            t.AddRange(new[] { s, s + 1, s + 2 });
            int c = v.Count;                                    // base
            v.Add(Vector3.zero); v.Add(p0); v.Add(p1);
            n.Add(Vector3.down); n.Add(Vector3.down); n.Add(Vector3.down);
            t.AddRange(new[] { c, c + 1, c + 2 });
        }
        return Finish("Cone", v, n, t);
    }

    private static Mesh BuildTorus(float major, float minor, int segMajor, int segMinor) {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        for (int i = 0; i <= segMajor; i++) {
            float a = 2 * Mathf.PI * i / segMajor;
            var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            for (int j = 0; j <= segMinor; j++) {
                float b = 2 * Mathf.PI * j / segMinor;
                Vector3 d = radial * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                v.Add(radial * major + d * minor);
                n.Add(d);
            }
        }
        for (int i = 0; i < segMajor; i++) {
            for (int j = 0; j < segMinor; j++) {
                int a = i * (segMinor + 1) + j, b = a + segMinor + 1;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        }
        return Finish("Torus", v, n, t);
    }

    private static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<int> t) {
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetTriangles(t, 0);
        FixWinding(m);
        m.RecalculateBounds();
        return m;
    }

    // Unity's front faces wind clockwise seen from outside (Cross(b − a, c − a) points out): flip any triangle whose
    // geometric normal points against its vertices' normals, so no builder above has to get the winding right by hand.
    private static void FixWinding(Mesh m) {
        Vector3[] v = m.vertices, n = m.normals;
        int[] t = m.triangles;
        for (int i = 0; i < t.Length; i += 3) {
            Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            Vector3 avg = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
            if (Vector3.Dot(face, avg) < 0) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
        }
        m.triangles = t;
    }
}
