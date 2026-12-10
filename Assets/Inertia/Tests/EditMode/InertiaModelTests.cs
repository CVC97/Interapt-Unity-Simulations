using System;
using System.Linq;
using NUnit.Framework;


// The inertia simulation's physics (Assets/Inertia/Physics), the list of the plan's section 6.1:
// primitives against textbook Θ, the cube isotropic, Steiner, orthonormal principal axes, composites = sum of parts,
// the ellipsoid's radius 1/√Θ, L⃗ normal to the ellipsoid, the torsion period, and Part B's marks.
public class InertiaModelTests {
    private const double Tol = 1e-12;

    private static Vec3d V(double x, double y, double z) => VecMath.V(x, y, z);

    private static void AssertMatrix(Mat3d expected, Mat3d actual, double tol) {
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                Assert.AreEqual(expected[i, j], actual[i, j], tol, $"element {i},{j}");
    }


    // ---- primitives ----

    [Test]
    public void PrimitivesMatchTextbook() {
        Assert.AreEqual(0.4 * 2 * 0.09, InertiaTensor.SolidSphere(2, 0.3).M22, Tol);
        Mat3d cyl = InertiaTensor.SolidCylinder(2, 0.1, 0.4);
        Assert.AreEqual(0.5 * 2 * 0.01, cyl.M22, Tol);                              // ½ m r²
        Assert.AreEqual(2 * (3 * 0.01 + 0.16) / 12, cyl.M00, Tol);                  // m (3r² + h²)/12
        Mat3d tube = InertiaTensor.HollowCylinder(1, 0.1, 0.2, 0);
        Assert.AreEqual(0.5 * (0.01 + 0.04), tube.M22, Tol);                        // ½ m (r_i² + r_o²)
        Mat3d box = InertiaTensor.Cuboid(3, 0.1, 0.2, 0.3);
        Assert.AreEqual(3 * (0.04 + 0.09) / 12, box.M00, Tol);
        Assert.AreEqual(3 * (0.01 + 0.09) / 12, box.M11, Tol);
        Assert.AreEqual(3 * (0.01 + 0.04) / 12, box.M22, Tol);
        // a thin rod about its centre: m l²/12
        Assert.AreEqual(0.5 * 0.36 / 12, InertiaTensor.SolidCylinder(0.5, 1e-6, 0.6).M00, 1e-12);
    }

    [Test]
    public void ThinRingTendsToMR2() {
        Assert.AreEqual(1.0 * 0.04, InertiaTensor.HollowCylinder(1, 0.2 - 1e-7, 0.2, 0).M22, 1e-7);
    }


    // ---- the cube ----

    [Test]
    public void CubeIsIsotropicInAnyOrientation() {
        RigidBodyModel cube = BodyCatalog.Create("cube");
        double face = cube.ThetaAboutCom(Vec3d.UnitZ);
        Assert.AreEqual(cube.Mass * 0.08 * 0.08 / 6, face, 1e-15);
        var rng = new Random(1);
        for (int i = 0; i < 50; i++) {
            Vec3d n = V(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5);
            Assert.AreEqual(face, cube.ThetaAboutCom(n), 1e-15);
        }
        Assert.AreEqual(face, cube.ThetaAboutCom(V(1, 1, 1)), 1e-15, "body diagonal (corner axis)");
        // and turned on the mount: the tensor in any frame is still a multiple of the identity
        Mat3d turned = InertiaTensor.Rotate(cube.InertiaAboutCom, Mounting.Orientation(0.7, 0.3));
        AssertMatrix(Mat3d.Identity * face, turned, 1e-15);
    }

    [Test]
    public void CornerAxisIsReachedByTiltAndYaw() {
        // yaw 45°, tilt arccos(1/√3) = 54.7356°: the axis runs along the body diagonal
        double tilt = Math.Acos(1 / Math.Sqrt(3));
        Vec3d n = Mounting.AxisInBody(tilt, Math.PI / 4);
        Assert.AreEqual(1 / Math.Sqrt(3), Math.Abs(n.X), 1e-12);
        Assert.AreEqual(1 / Math.Sqrt(3), Math.Abs(n.Y), 1e-12);
        Assert.AreEqual(1 / Math.Sqrt(3), Math.Abs(n.Z), 1e-12);
    }


    // ---- Steiner ----

    [Test]
    public void SteinerAddsMD2ForParallelAxes() {
        RigidBodyModel rod = BodyCatalog.Create("rod");
        double through = rod.ThetaAbout(Mounting.AxisPoint(rod, 0), Vec3d.UnitZ);
        foreach (double d in new[] { 0.02, 0.06, 0.12 }) {
            double off = rod.ThetaAbout(Mounting.AxisPoint(rod, d), Vec3d.UnitZ);
            Assert.AreEqual(through + rod.Mass * d * d, off, 1e-15);
            Assert.Greater(off, through, "smallest through the centre of mass");
        }
        // tensor form: shifting the tensor to the axis point gives the same Θ
        Mat3d shifted = InertiaTensor.Shift(rod.InertiaAboutCom, rod.Mass, V(-0.05, 0, 0));
        Assert.AreEqual(through + rod.Mass * 0.0025, shifted.M22, 1e-15);
    }

    [Test]
    public void SteinerBetweenTwoOffAxesNeedsTheCentreOfMass() {
        // Θ(d₂) − Θ(d₁) = m (d₂² − d₁²), not m (d₂ − d₁)²: the distance is measured from the centre of mass
        RigidBodyModel rod = BodyCatalog.Create("rod");
        double t1 = rod.ThetaAbout(Mounting.AxisPoint(rod, 0.04), Vec3d.UnitZ);
        double t2 = rod.ThetaAbout(Mounting.AxisPoint(rod, 0.10), Vec3d.UnitZ);
        Assert.AreEqual(rod.Mass * (0.01 - 0.0016), t2 - t1, 1e-15);
        Assert.Greater(Math.Abs(rod.Mass * 0.0036 - (t2 - t1)), 1e-6);
    }


    // ---- principal axes ----

    [Test]
    public void PrincipalAxesAreOrthonormalAndDiagonalise() {
        foreach (string id in BodyCatalog.Ids) {
            RigidBodyModel b = BodyCatalog.Create(id);
            PrincipalAxes p = b.Principal;
            for (int i = 0; i < 3; i++) {
                Assert.AreEqual(1, VecMath.Length(p.Axes[i]), 1e-12, $"{id} axis {i} normalised");
                for (int j = i + 1; j < 3; j++) Assert.AreEqual(0, Vec3d.Dot(p.Axes[i], p.Axes[j]), 1e-12, $"{id} {i}⊥{j}");
            }
            Assert.AreEqual(1, Vec3d.Dot(Vec3d.Cross(p.Axes[0], p.Axes[1]), p.Axes[2]), 1e-12, $"{id} right-handed");
            Assert.LessOrEqual(p.Moments[0], p.Moments[1]);
            Assert.LessOrEqual(p.Moments[1], p.Moments[2]);
            Mat3d r = p.Rotation;
            AssertMatrix(Mat3d.Diagonal(p.Moments[0], p.Moments[1], p.Moments[2]), r.Transpose() * b.InertiaAboutCom * r, 1e-15);
        }
    }

    [Test]
    public void JacobiFindsAKnownRotatedTensor() {
        Mat3d rot = Mat3d.AxisAngle(V(1, 2, 3), 0.8);
        Mat3d t = InertiaTensor.Rotate(Mat3d.Diagonal(1, 2, 5), rot);
        PrincipalAxes p = PrincipalAxes.Of(t);
        Assert.AreEqual(1, p.Moments[0], 1e-12);
        Assert.AreEqual(2, p.Moments[1], 1e-12);
        Assert.AreEqual(5, p.Moments[2], 1e-12);
        Assert.AreEqual(1, Math.Abs(Vec3d.Dot(p.Axes[0], rot.Column(0))), 1e-12);
        Assert.AreEqual(1, Math.Abs(Vec3d.Dot(p.Axes[2], rot.Column(2))), 1e-12);
    }

    [Test]
    public void TheCrossHasItsPrincipalAxesAlongItsBars() {
        RigidBodyModel cross = BodyCatalog.Create("cross");
        double a = BodyCatalog.CrossAngleDeg * Math.PI / 180;
        Vec3d longBar = V(Math.Sin(a), 0, Math.Cos(a));
        // the smallest Θ about the long bar (its weights lie on the axis), the largest about the plane's normal y
        Assert.AreEqual(1, Math.Abs(Vec3d.Dot(cross.Principal.Axes[0], longBar)), 1e-9);
        Assert.AreEqual(1, Math.Abs(cross.Principal.Axes[2].Y), 1e-9);
        // the tilt turns it in its plane: the axis stays in the x–z plane for every tilt
        for (int deg = 0; deg <= 180; deg += 15) Assert.AreEqual(0, Mounting.AxisInBody(deg * Math.PI / 180, 0).Y, 1e-12);
        // clearly different in the plane: the polar plot is a clear ellipse (semi-axes ≈ 2 : 1)
        double ratio = Math.Sqrt(cross.Principal.Moments[1] / cross.Principal.Moments[0]);
        Assert.That(ratio, Is.InRange(1.6, 2.6));
    }


    // ---- composites ----

    [Test]
    public void CompositeIsTheSumOfItsParts() {
        RigidBodyModel dumbbell = BodyCatalog.Create("dumbbell");
        Assert.AreEqual(0.35, dumbbell.Mass, 1e-15);
        Assert.AreEqual(0, VecMath.Length(dumbbell.CentreOfMass), 1e-15);
        // about z: rod m l²/12 + two weights (own transverse part + m d²)
        double rod = 0.05 * (3 * 0.004 * 0.004 + 0.09) / 12;
        double weight = 0.15 * (3 * 0.0004 + 0.0016) / 12 + 0.15 * 0.01;
        Assert.AreEqual(rod + 2 * weight, dumbbell.ThetaAboutCom(Vec3d.UnitZ), 1e-15);
        // about x (along the bar): only the parts' own axial terms
        Assert.AreEqual(0.5 * 0.05 * 0.004 * 0.004 + 2 * 0.5 * 0.15 * 0.0004, dumbbell.ThetaAboutCom(Vec3d.UnitX), 1e-15);
    }


    // ---- ellipsoid ----

    [Test]
    public void EllipsoidRadiusIsOneOverRootTheta() {
        RigidBodyModel cuboid = BodyCatalog.Create("cuboid", 4);
        var rng = new Random(2);
        for (int i = 0; i < 30; i++) {
            Vec3d n = VecMath.Normalized(V(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5));
            double r = cuboid.EllipsoidRadius(n);
            Assert.AreEqual(cuboid.EllipsoidScale / Math.Sqrt(cuboid.ThetaAboutCom(n)), r, 1e-12);
            // the point r n̂ lies on the ellipsoid xᵀ Θ x = scale²
            Vec3d x = n * r;
            Assert.AreEqual(cuboid.EllipsoidScale * cuboid.EllipsoidScale, Vec3d.Dot(x, cuboid.InertiaAboutCom * x), 1e-12);
        }
        // long body, long ellipsoid: the longest semi-axis along the longest edge (x)
        Assert.AreEqual(1, Math.Abs(cuboid.Principal.Axes[0].X), 1e-12);
        double[] semi = cuboid.EllipsoidSemiAxes;
        Assert.Greater(semi[0], semi[1]);
        Assert.Greater(semi[1], semi[2]);
    }

    [Test]
    public void TiltingRaisesTheLongEdge() {
        // tilt 0: the axis along the shortest edge (largest Θ); tilt 90°: along the longest (smallest Θ), radius × 2
        RigidBodyModel c = BodyCatalog.Create("cuboid", 4);
        double r0 = c.EllipsoidRadius(Mounting.AxisInBody(0, 0));
        double r90 = c.EllipsoidRadius(Mounting.AxisInBody(Math.PI / 2, 0));
        Assert.AreEqual(2, r90 / r0, 1e-9);
        RigidBodyModel d = BodyCatalog.Create("dumbbell");
        Assert.Greater(d.ThetaAboutCom(Mounting.AxisInBody(0, 0)) / d.ThetaAboutCom(Mounting.AxisInBody(Math.PI / 2, 0)), 20);
    }

    [Test]
    public void CuboidOfAspectOneIsACube() {
        RigidBodyModel c = BodyCatalog.Create("cuboid", 1);
        Assert.AreEqual(c.Principal.Moments[0], c.Principal.Moments[2], 1e-15);
    }

    [Test]
    public void DiscEllipsoidIsFlatAlongItsAxis() {
        RigidBodyModel disc = BodyCatalog.Create("disc");
        Assert.AreEqual(1, Math.Abs(disc.Principal.Axes[2].Z), 1e-12, "largest Θ about the disc's axis");
        Assert.Less(disc.EllipsoidRadius(Vec3d.UnitZ), disc.EllipsoidRadius(Vec3d.UnitX));
    }

    [Test]
    public void AngularMomentumIsNormalToTheEllipsoid() {
        RigidBodyModel b = BodyCatalog.Create("cuboid", 4);
        Mat3d rotation = Mounting.Orientation(0.6, 0.4);
        Mat3d world = FixedAxisRotation.WorldTensor(b.InertiaAboutCom, rotation);
        Vec3d omega = Vec3d.UnitZ * 3.0;
        Vec3d l = FixedAxisRotation.AngularMomentum(world, omega);
        // the ellipsoid in the lab frame: xᵀ Θ_world x = const; its normal at x is Θ_world x; x ∥ ω here
        Vec3d normal = world * VecMath.Normalized(omega);
        Assert.AreEqual(0, VecMath.Length(Vec3d.Cross(VecMath.Normalized(normal), VecMath.Normalized(l))), 1e-12);
        // not parallel to ω off the principal axes, so the bearing has to hold the axis
        Assert.Greater(VecMath.Length(Vec3d.Cross(VecMath.Normalized(l), Vec3d.UnitZ)), 0.05);
        Assert.Greater(VecMath.Length(FixedAxisRotation.BearingTorque(world, omega)), 0);
        // on a principal axis: L ∥ ω, no bearing torque
        Mat3d aligned = FixedAxisRotation.WorldTensor(b.InertiaAboutCom, Mounting.Orientation(0, 0));
        Assert.AreEqual(0, VecMath.Length(FixedAxisRotation.BearingTorque(aligned, omega)), 1e-15);
    }


    // ---- mounting ----

    [Test]
    public void AxisInBodyFollowsTiltAndYaw() {
        Vec3d upright = Mounting.AxisInBody(0, 1.2);
        Assert.AreEqual(1, upright.Z, 1e-15, "yaw alone turns the body about the axis");
        Vec3d tilted = Mounting.AxisInBody(Math.PI / 2, 0);
        Assert.AreEqual(0, tilted.Z, 1e-15);
        Assert.AreEqual(1, Math.Abs(tilted.X), 1e-15, "tilt 90° with no yaw: the axis along the body's x (the rod's length)");
        Vec3d turned = Mounting.AxisInBody(Math.PI / 2, Math.PI / 2);
        Assert.AreEqual(1, Math.Abs(turned.Y), 1e-15, "with yaw 90° first: along the body's y");
    }

    [Test]
    public void ExtentBelowClearsTheCarrier() {
        RigidBodyModel rod = BodyCatalog.Create("rod");
        Assert.AreEqual(0.004, rod.ExtentBelow(Mounting.Orientation(0, 0), Vec3d.UnitZ), 1e-12, "lying flat: half its thickness");
        Assert.AreEqual(0.004, rod.ExtentBelow(Mounting.Orientation(0, Math.PI / 2), Vec3d.UnitZ), 1e-12, "yaw keeps it flat");
        Assert.AreEqual(0.18, rod.ExtentBelow(Mounting.Orientation(Math.PI / 2, 0), Vec3d.UnitZ), 1e-12, "standing on its end");
        Assert.AreEqual(0.01, rod.ExtentBelow(Mounting.Orientation(Math.PI / 2, Math.PI / 2), Vec3d.UnitZ), 1e-12, "on its edge: half its width");
    }


    // ---- torsion ----

    [Test]
    public void TorsionPeriodIsTwoPiRootThetaOverD() {
        var osc = new TorsionOscillator(1.2e-3, 0.018, 0);
        osc.Start(0.5);
        double expected = 2 * Math.PI * Math.Sqrt(1.2e-3 / 0.018);
        Assert.AreEqual(expected, osc.Period, 1e-15);
        // measure: zero crossings downwards over 10 periods
        double dt = 0.001, last = osc.Phi, firstCross = -1, cross = -1;
        int crossings = 0;
        while (crossings < 11) {
            osc.Step(dt);
            if (last > 0 && osc.Phi <= 0) {
                double t = osc.Time - dt * osc.Phi / (osc.Phi - last);
                if (crossings == 0) firstCross = t;
                cross = t;
                crossings++;
            }
            last = osc.Phi;
        }
        Assert.AreEqual(expected, (cross - firstCross) / 10, 1e-6);
        Assert.AreEqual(0.5 * 0.018 * 0.25, osc.Energy, 1e-9, "no damping: energy kept");
    }

    [Test]
    public void SameMassFartherOutOscillatesSlower() {
        double carrier = TorsionDefaults.CarrierInertia;
        RigidBodyModel disc = BodyCatalog.Create("disc"), ring = BodyCatalog.Create("ring");
        Assert.AreEqual(disc.Mass, ring.Mass, 1e-15);
        var tDisc = new TorsionOscillator(disc.ThetaAboutCom(Vec3d.UnitZ) + carrier, TorsionDefaults.TorsionConstant, 0).Period;
        var tRing = new TorsionOscillator(ring.ThetaAboutCom(Vec3d.UnitZ) + carrier, TorsionDefaults.TorsionConstant, 0).Period;
        Assert.Greater(tRing, tDisc * 1.15);
    }

    [Test]
    public void PeriodsAreInTheLabsRange() {
        // the lab's periods: about 0.7–3 s (rough student data); every body upright, through its centre of mass
        foreach (string id in BodyCatalog.Ids) {
            RigidBodyModel b = BodyCatalog.Create(id);
            double t = new TorsionOscillator(b.ThetaAboutCom(Vec3d.UnitZ) + TorsionDefaults.CarrierInertia,
                                             TorsionDefaults.TorsionConstant, 0).Period;
            Assert.That(t, Is.InRange(0.6, 3.4), id);
        }
    }

    [Test]
    public void DampingDecaysTheAmplitude() {
        var osc = new TorsionOscillator(1e-3, 0.018, 0.05);
        osc.Start(1);
        for (int i = 0; i < 2000; i++) osc.Step(0.01);
        double expected = Math.Exp(-0.05 * 20);
        double amp = Math.Sqrt(2 * osc.Energy / 0.018);
        Assert.AreEqual(expected, amp, 0.02);
    }


    // ---- Part B ----

    private static FallingMassWheel Wheel(double m) =>
        new FallingMassWheel(WheelDefaults.WheelInertia, WheelDefaults.SmallRadius, WheelDefaults.RimRadius, WheelDefaults.FrictionTorque, m);

    [Test]
    public void FallingMassIsSlowerThanFreeFallAndTensionBelowWeight() {
        foreach (double m in new[] { 0.1, 0.2, 0.5, 1.0 }) {
            FallingMassWheel w = Wheel(m);
            Assert.Less(w.MassAcceleration, FallingMassWheel.G);
            Assert.Less(w.Tension, m * FallingMassWheel.G);
            Assert.Greater(w.Tension, 0);
            // the wheel's equation holds with that tension
            Assert.AreEqual(w.Tension * w.SmallRadius - w.FrictionTorque, w.WheelInertia * w.AngularAcceleration, 1e-12);
        }
        Assert.Greater(Wheel(1.0).RimAcceleration, Wheel(0.1).RimAcceleration);
    }

    [Test]
    public void MarkSpacingGrowsLinearlyInTime() {
        FallingMassWheel w = Wheel(0.2);
        var marks = w.Marks(0.1, 0.037, 0, new Random(3));
        Assert.Greater(marks.Count, 10);
        double a = w.RimAcceleration;
        for (int n = 1; n < marks.Count; n++) {
            double spacing = marks[n].Position - marks[n - 1].Position;
            // Δs = a Δt (t_n − Δt/2): linear in time, slope a Δt
            Assert.AreEqual(a * 0.1 * (marks[n].Time - 0.05), spacing, 1e-12);
        }
        Assert.LessOrEqual(marks.Last().Position, w.Circumference, "one revolution");
    }

    [Test]
    public void MarksPerRevolutionSuitTheStrip() {
        int heavy = Wheel(1.0).Marks(0.1, 0, 0, new Random(4)).Count;
        int light = Wheel(0.1).Marks(0.1, 0, 0, new Random(4)).Count;
        Assert.That(heavy, Is.InRange(10, 20));
        Assert.That(light, Is.InRange(35, 60));
    }

    [Test]
    public void SteppingMatchesTheClosedForm() {
        FallingMassWheel w = Wheel(0.5);
        w.Release();
        for (int i = 0; i < 100; i++) w.Step(0.01);
        Assert.AreEqual(0.5 * w.AngularAcceleration * 1.0, w.Angle, 1e-12);
    }
}
