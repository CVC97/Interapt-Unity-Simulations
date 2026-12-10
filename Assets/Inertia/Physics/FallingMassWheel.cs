using System;
using System.Collections.Generic;


// Part B: a mass m on a string over the small wheel (radius r) accelerates the large wheel (rim radius R, moment of
// inertia Θ about its axle, bearing friction torque τ_f). With the string's tension F:
//   mass:  m g − F = m a_m,   wheel: F r − τ_f = Θ α,   a_m = α r
// so α = (m g r − τ_f) / (Θ + m r²) and the paper on the rim moves with a = α R. F < m g while the mass accelerates.
// The time-mark wire marks the paper every Δt = 0.1 s. Θ itself is never reported (Gl. 2.7 is the Auswertung's).
public sealed class FallingMassWheel {
    public const double G = 9.81;

    public double WheelInertia { get; }
    public double SmallRadius { get; }
    public double RimRadius { get; }
    public double FrictionTorque { get; }
    public double Mass { get; private set; }

    public double Angle { get; private set; }           // rad turned since the release
    public double AngularVelocity { get; private set; }
    public double Time { get; private set; }            // s since the release
    public bool Released { get; private set; }

    public FallingMassWheel(double wheelInertia, double smallRadius, double rimRadius, double frictionTorque, double mass) {
        WheelInertia = wheelInertia;
        SmallRadius = smallRadius;
        RimRadius = rimRadius;
        FrictionTorque = frictionTorque;
        Mass = mass;
    }

    public double AngularAcceleration => Math.Max(0, (Mass * G * SmallRadius - FrictionTorque) / (WheelInertia + Mass * SmallRadius * SmallRadius));
    public double RimAcceleration => AngularAcceleration * RimRadius;              // a on the paper strip
    public double MassAcceleration => AngularAcceleration * SmallRadius;
    public double Tension => Mass * (G - MassAcceleration);
    public double Circumference => 2 * Math.PI * RimRadius;
    public double FallenDistance => Angle * SmallRadius;

    public void SetMass(double m) {
        if (m > 0) Mass = m;
    }

    public void Reset() {
        Angle = 0;
        AngularVelocity = 0;
        Time = 0;
        Released = false;
    }

    public void Release() {
        Reset();
        Released = true;
    }

    // constant α: exact steps
    public void Step(double dt) {
        if (!Released) return;
        double alpha = AngularAcceleration;
        Angle += AngularVelocity * dt + 0.5 * alpha * dt * dt;
        AngularVelocity += alpha * dt;
        Time += dt;
    }

    public bool OneRevolution => Angle >= 2 * Math.PI;

    // When the wire is released relative to its clock (phase in [0, Δt)), the marks of one revolution on the strip,
    // in metres from the paper position under the wire at the release, with Gaussian noise of the given rms (the wire
    // trembles a little). Only marks within one circumference, as the script asks for one revolution per mass.
    public List<TimeMark> Marks(double interval, double phase, double noiseRms, Random rng) {
        var marks = new List<TimeMark>();
        double a = RimAcceleration;
        if (a <= 0) return marks;
        for (int n = 0; ; n++) {
            double t = phase + n * interval;
            double s = 0.5 * a * t * t;
            if (s > Circumference) break;
            double noisy = s + noiseRms * Gaussian(rng);
            marks.Add(new TimeMark { Index = n, Time = t, Position = Math.Max(0, noisy) });
        }
        return marks;
    }

    private static double Gaussian(Random rng) {
        double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }
}


public struct TimeMark {
    public int Index;               // 0, 1, 2, … in the order the wire made them
    public double Time;             // s after the release
    public double Position;         // m along the strip
}


// The Part-B apparatus. Generic (L5 open): the accelerations of 0.1–1 kg give ~14–45 marks per revolution.
public static class WheelDefaults {
    public const double WheelInertia = 0.06;                       // kg m²
    public const double SmallRadius = 0.04;                        // m, the string's wheel
    public const double RimRadius = 0.25;                          // m, the paper on the rim
    public const double FrictionTorque = 0.002;                    // N m
    public const double MarkInterval = 0.1;                        // s (10 Hz)
    public const double MarkNoise = 0.0003;                        // m rms
    public const double ReadingStep = 0.0005;                      // m: a ruler read to half a millimetre
}
