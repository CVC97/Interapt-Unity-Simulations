using System;


// Inertia tensors of the primitives the bodies are built from, each about its own centre of mass and in its own frame
// (symmetry axis = z), and the operations to combine them: rotate, shift (Steiner in tensor form), Θ about an axis.
// Textbook formulas (Demtröder 1, Kap. 5.5; Gerthsen, Kap. 2.4).
public static class InertiaTensor {

    public static Mat3d SolidSphere(double m, double r) {
        double i = 0.4 * m * r * r;
        return Mat3d.Diagonal(i, i, i);
    }

    // full cylinder, axis z, height h
    public static Mat3d SolidCylinder(double m, double r, double h) {
        double ax = 0.5 * m * r * r;
        double tr = m * (3 * r * r + h * h) / 12.0;
        return Mat3d.Diagonal(tr, tr, ax);
    }

    // thick-walled tube, axis z
    public static Mat3d HollowCylinder(double m, double ri, double ro, double h) {
        double s = ri * ri + ro * ro;
        double ax = 0.5 * m * s;
        double tr = m * (3 * s + h * h) / 12.0;
        return Mat3d.Diagonal(tr, tr, ax);
    }

    // edges a, b, c along x, y, z
    public static Mat3d Cuboid(double m, double a, double b, double c) =>
        Mat3d.Diagonal(m * (b * b + c * c) / 12.0, m * (a * a + c * c) / 12.0, m * (a * a + b * b) / 12.0);

    // the inertia tensor of a part whose own frame is turned by r relative to the body frame: R I Rᵀ
    public static Mat3d Rotate(Mat3d i, Mat3d r) => r * i * r.Transpose();

    // about a point P, from the tensor about the centre of mass S; d = S − P (Steiner, tensor form):
    // I_P = I_S + m (|d|² E − d dᵀ)
    public static Mat3d Shift(Mat3d iCom, double m, Vec3d d) =>
        iCom + (Mat3d.Identity * Vec3d.Dot(d, d) - Mat3d.Outer(d, d)) * m;

    // Θ about the axis through point p with direction n (n need not be normalised):
    // Θ = n̂ᵀ I_S n̂ + m r⊥², r⊥ = the centre of mass' distance from the axis
    public static double AboutAxis(Mat3d iCom, double m, Vec3d com, Vec3d p, Vec3d n) {
        Vec3d u = VecMath.Normalized(n);
        Vec3d perp = VecMath.Perpendicular(com - p, u);
        return Vec3d.Dot(u, iCom * u) + m * Vec3d.Dot(perp, perp);
    }

    // Θ about an axis through the centre of mass
    public static double AboutAxis(Mat3d iCom, Vec3d n) {
        Vec3d u = VecMath.Normalized(n);
        return Vec3d.Dot(u, iCom * u);
    }
}


// principal axes of a symmetric tensor: eigenvalues ascending (smallest Θ first = longest semi-axis of the ellipsoid),
// eigenvectors as unit columns, right-handed
public readonly struct PrincipalAxes {
    public readonly double[] Moments;          // Θ_1 ≤ Θ_2 ≤ Θ_3
    public readonly Vec3d[] Axes;              // unit vectors, Axes[i] belongs to Moments[i]

    public PrincipalAxes(double[] moments, Vec3d[] axes) {
        Moments = moments;
        Axes = axes;
    }

    // the rotation whose columns are the axes: body frame of the ellipsoid → the frame the tensor was given in
    public Mat3d Rotation => Mat3d.FromColumns(Axes[0], Axes[1], Axes[2]);

    // cyclic Jacobi rotations; converges to machine precision for 3×3 within a few sweeps
    public static PrincipalAxes Of(Mat3d symmetric) {
        Mat3d a = symmetric;
        Mat3d v = Mat3d.Identity;
        for (int sweep = 0; sweep < 50; sweep++) {
            double off = a.M01 * a.M01 + a.M02 * a.M02 + a.M12 * a.M12;
            double scale = a.M00 * a.M00 + a.M11 * a.M11 + a.M22 * a.M22;
            if (off <= 1e-30 * Math.Max(scale, 1e-300)) break;
            for (int p = 0; p < 2; p++) {
                for (int q = p + 1; q < 3; q++) {
                    double apq = a[p, q];
                    if (Math.Abs(apq) < 1e-300) continue;
                    double theta = (a[q, q] - a[p, p]) / (2 * apq);
                    double t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    // a ← Jᵀ a J, v ← v J with J the rotation in the (p, q) plane
                    var j = Mat3d.Identity;
                    j[p, p] = c; j[q, q] = c; j[p, q] = s; j[q, p] = -s;
                    a = j.Transpose() * a * j;
                    v = v * j;
                }
            }
        }
        var order = new[] { 0, 1, 2 };
        double[] diag = { a.M00, a.M11, a.M22 };
        Array.Sort(order, (x, y) => diag[x].CompareTo(diag[y]));
        var moments = new double[3];
        var axes = new Vec3d[3];
        for (int i = 0; i < 3; i++) {
            moments[i] = diag[order[i]];
            axes[i] = VecMath.Normalized(v.Column(order[i]));
        }
        // right-handed: the third axis is the cross product of the first two
        if (Vec3d.Dot(Vec3d.Cross(axes[0], axes[1]), axes[2]) < 0) axes[2] = VecMath.Negate(axes[2]);
        return new PrincipalAxes(moments, axes);
    }
}
