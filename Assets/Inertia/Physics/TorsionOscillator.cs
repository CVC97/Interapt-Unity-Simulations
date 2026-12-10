using System;


// The torsion oscillation of carrier + body (Part A): Θ φ̈ = −D* φ − 2γΘ φ̇. Θ is the total (body about the axis plus the
// carrier). RK4 with substeps; for small γ the period is 2π √(Θ/D*). Changing Θ mid-swing (the student turns the body)
// keeps φ and φ̇, as a real body turned on a running carrier would roughly do.
public sealed class TorsionOscillator {
    public double Inertia { get; private set; }
    public double TorsionConstant { get; private set; }
    public double Damping { get; private set; }

    public double Phi { get; private set; }             // rad, from the rest position
    public double PhiDot { get; private set; }          // rad/s
    public double Time { get; private set; }            // s since the last Start

    public TorsionOscillator(double inertia, double torsionConstant, double damping) {
        if (inertia <= 0) throw new ArgumentOutOfRangeException(nameof(inertia));
        if (torsionConstant <= 0) throw new ArgumentOutOfRangeException(nameof(torsionConstant));
        Inertia = inertia;
        TorsionConstant = torsionConstant;
        Damping = Math.Max(0, damping);
    }

    public double Period => 2 * Math.PI * Math.Sqrt(Inertia / TorsionConstant);
    public double Energy => 0.5 * Inertia * PhiDot * PhiDot + 0.5 * TorsionConstant * Phi * Phi;

    // deflect by the amplitude and let go
    public void Start(double amplitudeRad) {
        Phi = amplitudeRad;
        PhiDot = 0;
        Time = 0;
    }

    // at rest in the rest position
    public void Stop() {
        Phi = 0;
        PhiDot = 0;
        Time = 0;
    }

    public void SetInertia(double inertia) {
        if (inertia > 0) Inertia = inertia;
    }

    public void SetTorsionConstant(double d) {
        if (d > 0) TorsionConstant = d;
    }

    public void Step(double dt, int substeps = 4) {
        double h = dt / substeps;
        for (int i = 0; i < substeps; i++) {
            (double k1p, double k1v) = (PhiDot, Accel(Phi, PhiDot));
            (double k2p, double k2v) = (PhiDot + 0.5 * h * k1v, Accel(Phi + 0.5 * h * k1p, PhiDot + 0.5 * h * k1v));
            (double k3p, double k3v) = (PhiDot + 0.5 * h * k2v, Accel(Phi + 0.5 * h * k2p, PhiDot + 0.5 * h * k2v));
            (double k4p, double k4v) = (PhiDot + h * k3v, Accel(Phi + h * k3p, PhiDot + h * k3v));
            Phi += h / 6 * (k1p + 2 * k2p + 2 * k3p + k4p);
            PhiDot += h / 6 * (k1v + 2 * k2v + 2 * k3v + k4v);
        }
        Time += dt;
    }

    private double Accel(double phi, double phiDot) => -TorsionConstant / Inertia * phi - 2 * Damping * phiDot;
}
