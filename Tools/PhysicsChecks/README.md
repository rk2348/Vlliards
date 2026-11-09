# Billiards physics verification

Run the analytic dynamics checks:

```powershell
dotnet run --project Tools/PhysicsChecks/PhysicsChecks.csproj
```

Run the Unity collision checks in a disposable project (the open game scene is not modified):

```powershell
& Tools/PhysicsChecks/run-unity-checks.ps1
```

The console suite executes the production `BilliardsPhysics.cs` directly. It checks the center-hit 5/7 sliding-to-rolling result, rolling deceleration, follow and draw after impact, cue torque, independent sidespin decay, stopping without reversal, timestep consistency, and 2,000 randomized kinetic-energy checks.

The Unity suite checks head-on and oblique impacts at multiple speeds, momentum/energy bounds, restitution, low-speed cushion rebound, ball-to-ball spin transfer and cushion spin response. Results are in `Temp/BilliardsCollisionChecks.log`.

# Runtime model

- Ball mass: 0.170097 kg; solid-sphere inertia `I = 2mr²/5`.
- SI reference ball radius: 28.575 mm. Scene gravity for cloth evolution is scaled to the existing visual ball radius. The existing table artwork and compact layout are preserved; this is not a regulation-size table conversion.
- Sliding friction 0.20; rolling resistance 0.01. The velocity solver splits a timestep at the no-slip transition. Generic Rigidbody damping is disabled.
- Ball restitution 0.95; rubber cushion restitution 0.85. Ball friction 0.05 and cushion friction 0.20 are configured as separate material pairs. Cloth friction is applied once by the analytic model, not again by a physics material.
- The simulation runs at up to 240 fixed steps per second, with CCD, increased solver iterations, explicit inertia and a low bounce threshold for gentle shots.
- Arrow keys adjust the cue contact point (up = follow, down = draw, left/right = sidespin); Backspace restores center. The cue delivers a velocity impulse and its corresponding off-center angular impulse. Existing momentum and spin are retained.
- Input cannot steer a launched ball while its shot is active. Between shots, the existing positioning controls remain part of this real-time game.

This remains a planar rigid-sphere approximation. Jump shots, cue elevation/masse, cue-tip squirt, cloth nap, cushion deformation/nose height and detailed pocket-jaw capture are not solved. Pockets retain the existing geometric detection and fall animation. Default coefficients are representative values, not a measurement of a particular table.

References:

- [pooltool ball parameters](https://github.com/ekiefl/pooltool/blob/main/pooltool/objects/ball/params.py)
- [The physics of pool/billiards](https://ekiefl.github.io/2020/04/24/pooltool-theory/)
- [Unity bounce threshold](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics-bounceThreshold.html)
