using System;
using System.Collections.Generic;


public enum PartShape { Sphere, Cylinder, Tube, Box }


// One primitive of a body: its shape and size, mass, centre (in the body frame) and orientation (part frame → body
// frame; the part's symmetry axis is its local z). Material is a display name only ("wood", "steel", "brass", …).
public sealed class BodyPart {
    public PartShape Shape;
    public double Mass;
    public double A, B, C;              // Sphere: A = r. Cylinder: A = r, C = h. Tube: A = r_i, B = r_o, C = h. Box: edges A, B, C (x, y, z)
    public Vec3d Position;
    public Mat3d Rotation = Mat3d.Identity;
    public string Material = "wood";

    // about its own centre, in its own frame
    public Mat3d LocalInertia => Shape switch {
        PartShape.Sphere => InertiaTensor.SolidSphere(Mass, A),
        PartShape.Cylinder => InertiaTensor.SolidCylinder(Mass, A, C),
        PartShape.Tube => InertiaTensor.HollowCylinder(Mass, A, B, C),
        _ => InertiaTensor.Cuboid(Mass, A, B, C),
    };

    // half-extents of the part's bounding box in its own frame
    public Vec3d HalfExtents => Shape switch {
        PartShape.Sphere => VecMath.V(A, A, A),
        PartShape.Cylinder => VecMath.V(A, A, C / 2),
        PartShape.Tube => VecMath.V(B, B, C / 2),
        _ => VecMath.V(A / 2, B / 2, C / 2),
    };
}


// A rigid body made of parts. Mass, centre of mass and the inertia tensor about the centre of mass follow from the parts
// (each part's tensor rotated into the body frame and shifted to the common centre of mass), the principal axes from the
// tensor. Nothing here knows about Unity; InertiaSim turns it into a pose and the views draw it.
public sealed class RigidBodyModel {
    public readonly string Id;
    public readonly IReadOnlyList<BodyPart> Parts;
    public readonly double Mass;
    public readonly Vec3d CentreOfMass;
    public readonly Mat3d InertiaAboutCom;
    public readonly PrincipalAxes Principal;
    public readonly double BoundingRadius;     // from the centre of mass, over every part's bounding box (m)
    public readonly double EllipsoidScale;     // display: semi-axis = EllipsoidScale / √Θ (m); the longest ≈ 1.15 × BoundingRadius

    public RigidBodyModel(string id, IReadOnlyList<BodyPart> parts) {
        Id = id;
        Parts = parts;
        double m = 0;
        Vec3d weighted = new Vec3d();
        foreach (BodyPart p in parts) {
            m += p.Mass;
            weighted = weighted + p.Position * p.Mass;
        }
        Mass = m;
        CentreOfMass = weighted * (1.0 / m);

        Mat3d total = Mat3d.Zero;
        double radius = 0;
        foreach (BodyPart p in parts) {
            Mat3d own = InertiaTensor.Rotate(p.LocalInertia, p.Rotation);
            total = total + InertiaTensor.Shift(own, p.Mass, p.Position - CentreOfMass);
            radius = Math.Max(radius, FarthestCorner(p));
        }
        InertiaAboutCom = total;
        Principal = PrincipalAxes.Of(total);
        BoundingRadius = radius;
        EllipsoidScale = 1.15 * radius * Math.Sqrt(Principal.Moments[0]);
    }

    // Θ about the axis through the body point p with direction n (both in body coordinates)
    public double ThetaAbout(Vec3d p, Vec3d n) => InertiaTensor.AboutAxis(InertiaAboutCom, Mass, CentreOfMass, p, n);

    // Θ about an axis through the centre of mass
    public double ThetaAboutCom(Vec3d n) => InertiaTensor.AboutAxis(InertiaAboutCom, n);

    // the ellipsoid's radius in direction n (display metres): EllipsoidScale / √Θ_n
    public double EllipsoidRadius(Vec3d n) => EllipsoidScale / Math.Sqrt(ThetaAboutCom(n));

    public double[] EllipsoidSemiAxes => new[] {
        EllipsoidScale / Math.Sqrt(Principal.Moments[0]),
        EllipsoidScale / Math.Sqrt(Principal.Moments[1]),
        EllipsoidScale / Math.Sqrt(Principal.Moments[2]),
    };

    // lowest point of the body below its centre of mass along the world vertical, for the body turned by rotation
    // (body → world): how far the mount must lift it so it clears the carrier
    public double ExtentBelow(Mat3d rotation, Vec3d up) {
        double lowest = 0;
        foreach (BodyPart p in Parts) {
            Vec3d h = p.HalfExtents;
            Mat3d toWorld = rotation * p.Rotation;
            Vec3d centre = rotation * (p.Position - CentreOfMass);
            double reach = Math.Abs(Vec3d.Dot(toWorld.Column(0), up)) * h.X
                         + Math.Abs(Vec3d.Dot(toWorld.Column(1), up)) * h.Y
                         + Math.Abs(Vec3d.Dot(toWorld.Column(2), up)) * h.Z;
            if (p.Shape == PartShape.Sphere) reach = p.A;
            lowest = Math.Max(lowest, reach - Vec3d.Dot(centre, up));
        }
        return lowest;
    }

    private double FarthestCorner(BodyPart p) {
        Vec3d h = p.HalfExtents;
        if (p.Shape == PartShape.Sphere) return VecMath.Length(p.Position - CentreOfMass) + p.A;
        double best = 0;
        for (int i = 0; i < 8; i++) {
            Vec3d corner = VecMath.V((i & 1) == 0 ? -h.X : h.X, (i & 2) == 0 ? -h.Y : h.Y, (i & 4) == 0 ? -h.Z : h.Z);
            // round parts: the corner of the box overstates the reach by up to √2; good enough for a display margin
            best = Math.Max(best, VecMath.Length(p.Position - CentreOfMass + p.Rotation * corner));
        }
        return best;
    }
}


// How a body sits on the vertical torsion axis. Body frame: z is the axis at tilt = yaw = 0, and the long bodies (rod,
// dumbbell, cuboid) lie along x. Yaw turns the body about its own z, then tilt turns it about the horizontal world y:
// R = Ry(tilt) · Rz(yaw). At yaw 0 a tilt therefore raises the body's x towards the axis (the rod stands up at 90°);
// the axis direction in body coordinates is Rᵀ ẑ = (polar angle tilt from the body's z, azimuth set by yaw). The
// torsion angle φ(t) turns everything about the world z on top of that.
public static class Mounting {
    public static Mat3d Orientation(double tiltRad, double yawRad) => Mat3d.RotationY(tiltRad) * Mat3d.RotationZ(yawRad);

    public static Vec3d AxisInBody(double tiltRad, double yawRad) => Orientation(tiltRad, yawRad).Transpose() * Vec3d.UnitZ;

    // the body point the axis passes through: the centre of mass moved by offset along the body's x (the rod's holes)
    public static Vec3d AxisPoint(RigidBodyModel body, double offset) => body.CentreOfMass + Vec3d.UnitX * offset;
}


// Spinning about a fixed axis with constant ω⃗ (Vertiefung, p8): L⃗ = Θ ω⃗ with the tensor turned into the lab frame. L⃗
// turns with the body, so the bearing must supply D⃗ = dL⃗/dt = ω⃗ × L⃗; zero only on a principal axis.
public static class FixedAxisRotation {
    public static Mat3d WorldTensor(Mat3d bodyTensor, Mat3d rotation) => InertiaTensor.Rotate(bodyTensor, rotation);
    public static Vec3d AngularMomentum(Mat3d worldTensor, Vec3d omega) => worldTensor * omega;
    public static Vec3d BearingTorque(Mat3d worldTensor, Vec3d omega) => Vec3d.Cross(omega, worldTensor * omega);
}
