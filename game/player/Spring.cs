using System;
using Apoptosis.Rules;

namespace Apoptosis;

/// <summary>What gives the camera and the gun their weight.</summary>
public struct Spring(double freq, double damping)
{
    public double X, V;

    public double Advance(double target, double dt)
    {
        (X, V) = MoveMath.Spring(X, V, target, freq, damping, dt);
        return X;
    }

    // Makes the spring peak near `size`.
    public void Punch(double size) => V += size * freq * 2 * Math.PI * 1.6;
}
