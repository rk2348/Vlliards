// Executed in a disposable Unity project by run-unity-checks.ps1.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vlliards.Desktop;

public static class BilliardsPhysicsValidation
{
    private static int checks;
    private static Scene scene;
    private static PhysicsScene physics;
    private static PhysicsMaterial ballMaterial, railMaterial;
    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++;
    }
    private static Rigidbody Ball(Vector3 position)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * .54f;
        go.GetComponent<Collider>().sharedMaterial = ballMaterial;
        go.GetComponent<Collider>().contactOffset = .0005f;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = BilliardsPhysics.Mass;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionY;
        rb.linearDamping = rb.angularDamping = 0;
        rb.maxAngularVelocity = 500;
        rb.sleepThreshold = .000001f;
        rb.solverIterations = 20;
        rb.solverVelocityIterations = 12;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        return rb;
    }
    private static void Clear()
    {
        if (!scene.IsValid()) return;
        foreach (var go in scene.GetRootGameObjects()) UnityEngine.Object.DestroyImmediate(go);
    }
    private static Vector3 Collision(float speed, float sideSpin, bool offset)
    {
        Clear();
        var a = Ball(new Vector3(0,.3f,-1));
        var b = Ball(new Vector3(offset ? .27f : 0,.3f,0));
        a.linearVelocity = Vector3.forward * speed;
        a.angularVelocity = Vector3.up * sideSpin;
        Physics.SyncTransforms();
        for (int i=0;i<1500 && b.linearVelocity.sqrMagnitude < .000001f;i++) physics.Simulate(1f/240);
        Expect(b.linearVelocity.z > 0, "Object ball must receive forward momentum.");
        Expect((a.linearVelocity+b.linearVelocity-Vector3.forward*speed).magnitude < .02f, "Ball-ball collision must conserve horizontal momentum.");
        double initial = speed*speed + .4*.27*.27*sideSpin*sideSpin;
        double after = a.linearVelocity.sqrMagnitude+b.linearVelocity.sqrMagnitude+.4*.27*.27*(a.angularVelocity.sqrMagnitude+b.angularVelocity.sqrMagnitude);
        Expect(after <= initial*1.005+.0001, "Collision must not create kinetic energy.");
        if (!offset && sideSpin == 0)
        {
            Expect(Mathf.Abs(b.linearVelocity.z/speed-.975f) < .015f, "Head-on speed transfer must agree with e=0.95.");
            Expect(Mathf.Abs(a.linearVelocity.z/speed-.025f) < .015f, "Center-hit cue ball must nearly stop.");
        }
        return b.linearVelocity;
    }
    private static Vector3 Cushion(float speed, float sideSpin)
    {
        Clear();
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        SceneManager.MoveGameObjectToScene(wall,scene);
        wall.transform.position=new Vector3(0,.3f,.1f);
        wall.transform.localScale=new Vector3(10,1,.2f);
        wall.GetComponent<Collider>().sharedMaterial=railMaterial;
        var ball=Ball(new Vector3(0,.3f,-.4f));
        ball.linearVelocity=Vector3.forward*speed;
        ball.angularVelocity=Vector3.up*sideSpin;
        Physics.SyncTransforms();
        for (int i=0;i<1600 && ball.linearVelocity.z>=0;i++) physics.Simulate(1f/240);
        Expect(ball.linearVelocity.z<0,"Cushion must reflect even a slow ball.");
        if (sideSpin==0) Expect(Mathf.Abs(ball.linearVelocity.z/speed+.85f)<.025f,"Cushion must use its own 0.85 restitution.");
        return ball.linearVelocity;
    }
    public static void Run()
    {
        if (!Application.isPlaying)
        {
            SessionState.SetBool("BilliardsChecks.Run", true);
            SessionState.SetFloat("BilliardsChecks.Deadline", (float)EditorApplication.timeSinceStartup + 120);
            EditorApplication.EnterPlaymode();
            return;
        }
        float previous=Physics.bounceThreshold;
        Physics.bounceThreshold=.01f;
        try
        {
            scene=SceneManager.CreateScene("Isolated billiards checks",new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics=scene.GetPhysicsScene();
            float f=Mathf.Sqrt(BilliardsPhysics.BallFriction);
            ballMaterial=new PhysicsMaterial { bounciness=BilliardsPhysics.BallRestitution, dynamicFriction=f,staticFriction=f,
                frictionCombine=PhysicsMaterialCombine.Multiply,bounceCombine=PhysicsMaterialCombine.Minimum };
            railMaterial=new PhysicsMaterial { bounciness=BilliardsPhysics.CushionRestitution,dynamicFriction=BilliardsPhysics.CushionFriction/f,staticFriction=BilliardsPhysics.CushionFriction/f,
                frictionCombine=PhysicsMaterialCombine.Multiply,bounceCombine=PhysicsMaterialCombine.Minimum };
            foreach (float speed in new[]{.5f,10f,30f}) { Collision(speed,0,false); Collision(speed,0,true); }
            Vector3 noSpin=Collision(10,0,false), spin=Collision(10,80,false);
            Expect(Mathf.Abs(spin.x-noSpin.x)>.001f,"Side spin must transfer tangential momentum to the object ball.");
            foreach(float speed in new[]{.05f,.5f,10f,30f}) Cushion(speed,0);
            Expect(Mathf.Abs(Cushion(10,80).x-Cushion(10,0).x)>.001f,"Side spin must change the cushion rebound direction.");
            Debug.Log("BILLIARDS_COLLISIONS PASS: "+checks+" checks.");
        }
        finally
        {
            Clear();
            Physics.bounceThreshold=previous;
            if(ballMaterial!=null) UnityEngine.Object.DestroyImmediate(ballMaterial);
            if(railMaterial!=null) UnityEngine.Object.DestroyImmediate(railMaterial);
        }
    }

    [InitializeOnLoadMethod]
    private static void Watch()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("BilliardsChecks.Run", false)) return;
            SessionState.SetBool("BilliardsChecks.Run", false);
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        };
        EditorApplication.update += () =>
        {
            if (SessionState.GetBool("BilliardsChecks.Run", false) && EditorApplication.timeSinceStartup > SessionState.GetFloat("BilliardsChecks.Deadline",float.MaxValue))
            {
                Debug.LogError("Billiards collision checks timed out entering play mode.");
                EditorApplication.Exit(1);
            }
        };
    }
}
