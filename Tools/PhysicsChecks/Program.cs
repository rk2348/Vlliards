using System;
using UnityEngine;
using Vlliards.Desktop;

internal static class Program
{
    private static int checks;
    private static void Expect(bool passed, string message)
    {
        if (!passed) throw new Exception(message);
        checks++;
    }
    private static double Energy(Vector3 v, Vector3 w, float r)
        => .5 * v.sqrMagnitude + .2 * r * r * w.sqrMagnitude;

    public static void Main()
    {
        const float r = .27f;
        float g = 9.81f * r / BilliardsPhysics.RealRadius;
        Vector3 v = Vector3.forward * 10, w = Vector3.zero;
        BilliardsPhysics.StepCloth(ref v, ref w, r, 10 / (3.5f * .2f * g));
        Expect(Math.Abs(v.z - 50f / 7) < .0001, "Center shot must reach rolling at 5/7 of initial speed.");
        Expect(BilliardsPhysics.ContactSlip(v, w, r).magnitude < .0001, "Slide must converge to no-slip rolling.");

        v = Vector3.forward * 10; w = Vector3.right * (10/r);
        BilliardsPhysics.StepCloth(ref v, ref w, r, .2f);
        Expect(Math.Abs(v.z - (10 - .01f*g*.2f)) < .0001, "Rolling slowdown must be constant, not exponential.");
        Expect(BilliardsPhysics.ContactSlip(v, w, r).magnitude < .0001, "Rolling spin must agree with surface speed.");

        v = Vector3.zero; w = Vector3.left * 20;
        BilliardsPhysics.StepCloth(ref v, ref w, r, .1f);
        Expect(v.z < 0, "Backspin retained after impact must draw the cue ball backwards.");
        v = Vector3.zero; w = Vector3.right * 20;
        BilliardsPhysics.StepCloth(ref v, ref w, r, .1f);
        Expect(v.z > 0, "Topspin retained after impact must follow forward.");

        Vector3 top = BilliardsPhysics.CueAngularImpulse(Vector3.forward, new Vector2(0,.4f),10,r);
        Expect(Math.Abs(top.x - 10/r) < .0001, "Two-fifths-radius top hit must produce natural rolling spin.");
        Expect(BilliardsPhysics.CueAngularImpulse(Vector3.forward, new Vector2(.5f,0),10,r).y < 0, "Side hit torque must have the correct sign.");
        Expect(BilliardsPhysics.CueAngularImpulse(Vector3.forward, Vector2.zero,10,r) == Vector3.zero, "Center hit must not invent spin.");

        v = Vector3.forward * .01f; w = Vector3.right * (.01f/r);
        BilliardsPhysics.StepCloth(ref v, ref w, r, 10);
        Expect(v == Vector3.zero && w == Vector3.zero, "A rolling ball must stop without oscillating or reversing.");
        v = Vector3.zero; w = Vector3.up * 20;
        BilliardsPhysics.StepCloth(ref v, ref w, r, .1f);
        Expect(v == Vector3.zero && w.y > 0 && w.y < 20, "Stationary side spin decays without producing translation.");

        v = new Vector3(2,0,10); w = new Vector3(-12,8,9);
        Vector3 fineV = v, fineW = w;
        BilliardsPhysics.StepCloth(ref v, ref w, r, .5f);
        for (int i=0;i<120;i++) BilliardsPhysics.StepCloth(ref fineV,ref fineW,r,1f/240);
        Expect((v-fineV).magnitude < .001 && (w-fineW).magnitude < .001, "Velocity evolution must be independent of timestep partition.");

        Vector3 largeV = Vector3.forward*10, largeW = Vector3.left*12;
        Vector3 realV = largeV*(BilliardsPhysics.RealRadius/r), realW = largeW;
        BilliardsPhysics.StepCloth(ref largeV,ref largeW,r,.2f);
        BilliardsPhysics.StepCloth(ref realV,ref realW,BilliardsPhysics.RealRadius,.2f);
        Expect((largeV*(BilliardsPhysics.RealRadius/r)-realV).magnitude < .0001f && (largeW-realW).magnitude < .0001f,
            "Enlarging scene geometry must preserve physical velocities and spin in SI units.");

        var random = new System.Random(147);
        for (int i=0;i<2000;i++)
        {
            v = new Vector3((float)random.NextDouble()*30-15,0,(float)random.NextDouble()*30-15);
            w = new Vector3((float)random.NextDouble()*100-50,(float)random.NextDouble()*100-50,(float)random.NextDouble()*100-50);
            double before = Energy(v,w,r);
            BilliardsPhysics.StepCloth(ref v,ref w,r,(float)random.NextDouble()*.05f);
            Expect(Energy(v,w,r) <= before + .0001, "Cloth friction must never add total kinetic energy.");
        }
        Console.WriteLine($"PASS: {checks} billiards dynamics checks.");
    }
}
