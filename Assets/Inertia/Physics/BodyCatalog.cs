using System;
using System.Collections.Generic;


// The bodies of the simulation. Generic on purpose (the module's design_notes.md, spoiler rule 1): neither the lab's
// dimensions nor its masses, so no Θ of a lab body can be read off. Sizes and masses are chosen so that, with the
// carrier and the spring below (TorsionDefaults), the periods fall in the lab's range of roughly 0.7–3 s.
//
// Body frame: z up (the torsion axis at tilt = yaw = 0), origin at the centre of mass.
public static class BodyCatalog {
    // ids the page may send (SetBody, preset key "body")
    public static readonly string[] Ids = {
        "sphere", "cylinder", "hollowCylinder", "disc", "ring", "cube", "rod", "dumbbell", "cuboid", "cross",
    };

    public const double CuboidVolume = 5.76e-4;                    // m³, kept for every aspect ratio
    public const double CrossAngleDeg = 20;                        // the Übungskörper's long bar, from the mount's 0° mark

    public static bool Exists(string id) => Array.IndexOf(Ids, id) >= 0;

    // aspect: the cuboid's edge ratio k (edges k : √k : 1 along x, y, z; 1 = cube), ignored by the others
    public static RigidBodyModel Create(string id, double aspect = 4) {
        var parts = new List<BodyPart>();
        switch (id) {
            case "sphere":                                         // Kugel, wood
                parts.Add(new BodyPart { Shape = PartShape.Sphere, Mass = 0.63, A = 0.06 });
                break;
            case "cylinder":                                       // Vollzylinder, wood, standing
                parts.Add(new BodyPart { Shape = PartShape.Cylinder, Mass = 0.40, A = 0.045, C = 0.09 });
                break;
            case "hollowCylinder":                                 // Hohlzylinder, aluminium, standing
                parts.Add(new BodyPart { Shape = PartShape.Tube, Mass = 0.30, A = 0.035, B = 0.045, C = 0.08, Material = "aluminium" });
                break;
            case "disc":                                           // Scheibe, dark metal (polished steel showed white on the
                                                                   // light stage); same mass as the ring
                parts.Add(new BodyPart { Shape = PartShape.Cylinder, Mass = 0.50, A = 0.08, C = 0.010, Material = "dark" });
                break;
            case "ring":                                           // Ring; same mass and outer radius as the disc
                parts.Add(new BodyPart { Shape = PartShape.Tube, Mass = 0.50, A = 0.068, B = 0.08, C = 0.012, Material = "dark" });
                break;
            case "cube":                                           // Würfel, wood
                parts.Add(new BodyPart { Shape = PartShape.Box, Mass = 0.36, A = 0.08, B = 0.08, C = 0.08 });
                break;
            case "rod":                                            // Stab, flat bar along x with holes every 2 cm
                parts.Add(new BodyPart { Shape = PartShape.Box, Mass = 0.20, A = 0.36, B = 0.02, C = 0.008, Material = "aluminium" });
                break;
            case "dumbbell":                                       // Hantel: thin rod with two brass weights
                parts.Add(Rod(0.05, 0.004, 0.30, Vec3d.UnitX, new Vec3d(), "steel"));
                parts.Add(Weight(0.15, 0.02, 0.04, Vec3d.UnitX, VecMath.V(0.10, 0, 0)));
                parts.Add(Weight(0.15, 0.02, 0.04, Vec3d.UnitX, VecMath.V(-0.10, 0, 0)));
                break;
            case "cuboid":                                         // Quader with edges k : √k : 1, constant volume
                double k = Math.Max(1, aspect);
                double c = Math.Pow(CuboidVolume / Math.Pow(k, 1.5), 1.0 / 3);
                parts.Add(new BodyPart { Shape = PartShape.Box, Mass = 0.40, A = c * k, B = c * Math.Sqrt(k), C = c });
                break;
            case "cross":                                          // Übungskörper: two different dumbbells crossed in the
                                                                   // x–z plane (normal y, the tilt's axis), the long bar
                                                                   // at 20° from z
                double a = CrossAngleDeg * Math.PI / 180;
                Vec3d u1 = VecMath.V(Math.Sin(a), 0, Math.Cos(a));
                Vec3d u2 = VecMath.V(Math.Cos(a), 0, -Math.Sin(a));
                parts.Add(Rod(0.04, 0.004, 0.24, u1, new Vec3d(), "steel"));
                parts.Add(Rod(0.03, 0.004, 0.16, u2, new Vec3d(), "steel"));
                parts.Add(Weight(0.10, 0.016, 0.03, u1, u1 * 0.09));
                parts.Add(Weight(0.10, 0.016, 0.03, u1, u1 * -0.09));
                parts.Add(Weight(0.05, 0.013, 0.022, u2, u2 * 0.06, "aluminium"));
                parts.Add(Weight(0.05, 0.013, 0.022, u2, u2 * -0.06, "aluminium"));
                parts.Add(new BodyPart {                           // hub, its axis along y (the turning axis)
                    Shape = PartShape.Cylinder, Mass = 0.03, A = 0.015, C = 0.012, Material = "dark",
                    Rotation = Mat3d.FromTo(Vec3d.UnitZ, Vec3d.UnitY),
                });
                break;
            default:
                throw new ArgumentException($"unknown body \"{id}\"");
        }
        return new RigidBodyModel(id, parts);
    }

    private static BodyPart Rod(double m, double r, double length, Vec3d along, Vec3d centre, string material) =>
        new BodyPart { Shape = PartShape.Cylinder, Mass = m, A = r, C = length, Position = centre,
                       Rotation = Mat3d.FromTo(Vec3d.UnitZ, along), Material = material };

    private static BodyPart Weight(double m, double r, double h, Vec3d along, Vec3d centre, string material = "brass") =>
        new BodyPart { Shape = PartShape.Cylinder, Mass = m, A = r, C = h, Position = centre,
                       Rotation = Mat3d.FromTo(Vec3d.UnitZ, along), Material = material };
}


// The torsion apparatus (Drehgestell). Generic, like the bodies; D* is the lab's order of magnitude (L4).
public static class TorsionDefaults {
    public const double TorsionConstant = 0.018;                   // D*, N m/rad
    public const double CarrierInertia = 2.4e-4;                   // the carrier (flat hollow cylinder), kg m² (L1)
    public const double Damping = 0.01;                            // amplitude decays as e^(−γt), γ in 1/s
}
