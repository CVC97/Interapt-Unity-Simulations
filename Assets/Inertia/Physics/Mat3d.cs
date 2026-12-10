using System;


// 3×3 matrix in double precision, row-major (Mij = row i, column j). Used for inertia tensors (symmetric) and rotations
// (orthonormal, active: R·v turns v). Right-handed physics frame, z up, as Vec3d (design_notes.md, section 2).
public struct Mat3d {
    public double M00, M01, M02;
    public double M10, M11, M12;
    public double M20, M21, M22;

    public static readonly Mat3d Identity = Diagonal(1, 1, 1);
    public static readonly Mat3d Zero = new Mat3d();


    public static Mat3d Diagonal(double a, double b, double c) => new Mat3d { M00 = a, M11 = b, M22 = c };

    public static Mat3d FromRows(Vec3d r0, Vec3d r1, Vec3d r2) => new Mat3d {
        M00 = r0.X, M01 = r0.Y, M02 = r0.Z,
        M10 = r1.X, M11 = r1.Y, M12 = r1.Z,
        M20 = r2.X, M21 = r2.Y, M22 = r2.Z,
    };

    public static Mat3d FromColumns(Vec3d c0, Vec3d c1, Vec3d c2) => FromRows(c0, c1, c2).Transpose();

    // a bᵀ
    public static Mat3d Outer(Vec3d a, Vec3d b) => FromRows(b * a.X, b * a.Y, b * a.Z);

    public Vec3d Row(int i) => i switch {
        0 => new Vec3d { X = M00, Y = M01, Z = M02 },
        1 => new Vec3d { X = M10, Y = M11, Z = M12 },
        _ => new Vec3d { X = M20, Y = M21, Z = M22 },
    };

    public Vec3d Column(int j) => j switch {
        0 => new Vec3d { X = M00, Y = M10, Z = M20 },
        1 => new Vec3d { X = M01, Y = M11, Z = M21 },
        _ => new Vec3d { X = M02, Y = M12, Z = M22 },
    };

    public double this[int i, int j] {
        get => i switch {
            0 => j == 0 ? M00 : j == 1 ? M01 : M02,
            1 => j == 0 ? M10 : j == 1 ? M11 : M12,
            _ => j == 0 ? M20 : j == 1 ? M21 : M22,
        };
        set {
            switch (i * 3 + j) {
                case 0: M00 = value; break;
                case 1: M01 = value; break;
                case 2: M02 = value; break;
                case 3: M10 = value; break;
                case 4: M11 = value; break;
                case 5: M12 = value; break;
                case 6: M20 = value; break;
                case 7: M21 = value; break;
                default: M22 = value; break;
            }
        }
    }

    public Mat3d Transpose() => new Mat3d {
        M00 = M00, M01 = M10, M02 = M20,
        M10 = M01, M11 = M11, M12 = M21,
        M20 = M02, M21 = M12, M22 = M22,
    };

    public double Trace => M00 + M11 + M22;

    public static Mat3d operator +(Mat3d a, Mat3d b) => new Mat3d {
        M00 = a.M00 + b.M00, M01 = a.M01 + b.M01, M02 = a.M02 + b.M02,
        M10 = a.M10 + b.M10, M11 = a.M11 + b.M11, M12 = a.M12 + b.M12,
        M20 = a.M20 + b.M20, M21 = a.M21 + b.M21, M22 = a.M22 + b.M22,
    };

    public static Mat3d operator -(Mat3d a, Mat3d b) => a + b * -1.0;

    public static Mat3d operator *(Mat3d a, double s) => new Mat3d {
        M00 = a.M00 * s, M01 = a.M01 * s, M02 = a.M02 * s,
        M10 = a.M10 * s, M11 = a.M11 * s, M12 = a.M12 * s,
        M20 = a.M20 * s, M21 = a.M21 * s, M22 = a.M22 * s,
    };

    public static Vec3d operator *(Mat3d a, Vec3d v) => new Vec3d {
        X = a.M00 * v.X + a.M01 * v.Y + a.M02 * v.Z,
        Y = a.M10 * v.X + a.M11 * v.Y + a.M12 * v.Z,
        Z = a.M20 * v.X + a.M21 * v.Y + a.M22 * v.Z,
    };

    public static Mat3d operator *(Mat3d a, Mat3d b) {
        var r = new Mat3d();
        for (int i = 0; i < 3; i++) {
            for (int j = 0; j < 3; j++) {
                r[i, j] = a[i, 0] * b[0, j] + a[i, 1] * b[1, j] + a[i, 2] * b[2, j];
            }
        }
        return r;
    }


    // ---- rotations (active, right-handed: positive angles turn counterclockwise seen from the axis' tip) ----

    public static Mat3d RotationX(double a) {
        double c = Math.Cos(a), s = Math.Sin(a);
        return new Mat3d { M00 = 1, M11 = c, M12 = -s, M21 = s, M22 = c };
    }

    public static Mat3d RotationY(double a) {
        double c = Math.Cos(a), s = Math.Sin(a);
        return new Mat3d { M00 = c, M02 = s, M11 = 1, M20 = -s, M22 = c };
    }

    public static Mat3d RotationZ(double a) {
        double c = Math.Cos(a), s = Math.Sin(a);
        return new Mat3d { M00 = c, M01 = -s, M10 = s, M11 = c, M22 = 1 };
    }

    // Rodrigues; the axis need not be normalised
    public static Mat3d AxisAngle(Vec3d axis, double a) {
        Vec3d n = VecMath.Normalized(axis);
        double c = Math.Cos(a), s = Math.Sin(a);
        var k = new Mat3d { M01 = -n.Z, M02 = n.Y, M10 = n.Z, M12 = -n.X, M20 = -n.Y, M21 = n.X };
        return Identity + k * s + k * k * (1 - c);
    }

    // the rotation that turns the unit vector from onto the unit vector to (shortest way)
    public static Mat3d FromTo(Vec3d from, Vec3d to) {
        Vec3d f = VecMath.Normalized(from), t = VecMath.Normalized(to);
        Vec3d axis = Vec3d.Cross(f, t);
        double s = VecMath.Length(axis), c = Vec3d.Dot(f, t);
        if (s < 1e-12) {
            if (c > 0) return Identity;
            // opposite: half a turn about any axis perpendicular to f
            Vec3d any = Math.Abs(f.X) < 0.9 ? Vec3d.UnitX : Vec3d.UnitY;
            return AxisAngle(Vec3d.Cross(f, any), Math.PI);
        }
        return AxisAngle(axis, Math.Atan2(s, c));
    }

    public override string ToString() =>
        $"[{M00:G4} {M01:G4} {M02:G4}; {M10:G4} {M11:G4} {M12:G4}; {M20:G4} {M21:G4} {M22:G4}]";
}


// what Vec3d (Assets/Shared) doesn't have; kept here so the shared struct stays as the precession uses it
public static class VecMath {
    public static Vec3d V(double x, double y, double z) => new Vec3d { X = x, Y = y, Z = z };
    public static double Length(Vec3d v) => Math.Sqrt(Vec3d.Dot(v, v));
    public static Vec3d Normalized(Vec3d v) {
        double l = Length(v);
        return l < 1e-15 ? new Vec3d() : v * (1.0 / l);
    }
    public static Vec3d Negate(Vec3d v) => v * -1.0;
    // the part of v perpendicular to the unit vector n
    public static Vec3d Perpendicular(Vec3d v, Vec3d n) => v - n * Vec3d.Dot(v, n);
}
