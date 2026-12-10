using UnityEngine;


// Physics (right-handed, z up, Mat3d/Vec3d) → Unity (left-handed, y up). Vectors swap y and z (PhysicsToUnity, shared).
// A rotation matrix R maps to P R P with P the y–z swap; its Unity basis vectors are the images of the physics columns,
// so the quaternion comes from LookRotation(forward = image of R's y column, up = image of R's z column). No angle signs
// to get wrong (the precession's lesson, the Unity repo's design_notes.md section 3).
public static class InertiaUnity {
    public static Vector3 V(Vec3d v) => PhysicsToUnity.Vector(v);

    public static Quaternion Q(Mat3d r) =>
        Quaternion.LookRotation(PhysicsToUnity.Vector(r.Column(1)), PhysicsToUnity.Vector(r.Column(2)));

    // a box's edges A, B, C (physics x, y, z) as a Unity local scale (x, y, z)
    public static Vector3 BoxScale(double a, double b, double c) => new Vector3((float)a, (float)c, (float)b);

    // module colours (sRGB), as the module's styles.css
    public static readonly Color UniBlau1 = new Color32(21, 50, 104, 255);          // ω
    public static readonly Color UniBlau3 = new Color32(0, 145, 200, 255);          // L
    public static readonly Color PhysikGelb = new Color32(253, 166, 66, 255);       // D (torque)
    public static readonly Color UniBlau4 = new Color32(80, 165, 210, 255);          // Θ: the ellipsoid, its radius, the plots' points
    public static readonly Color Graphite = new Color32(70, 75, 85, 255);           // axes, plot frames, marks
}
