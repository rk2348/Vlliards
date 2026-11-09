using UnityEngine;

namespace Vlliards.Desktop
{
    // Solid-sphere dynamics on a horizontal cloth. SI reference parameters:
    // https://pooltool.readthedocs.io/en/latest/autoapi/pooltool/index.html
    public static class BilliardsPhysics
    {
        public const float RealRadius = .028575f;
        public const float Mass = .170097f;
        public const float SlidingFriction = .2f;
        public const float RollingFriction = .01f;
        public const float BallRestitution = .95f;
        public const float CushionRestitution = .85f;
        public const float BallFriction = .05f;
        public const float CushionFriction = .2f;

        public static Vector3 ContactSlip(Vector3 velocity, Vector3 angularVelocity, float radius)
            => velocity + Vector3.Cross(angularVelocity, -Vector3.up * radius);

        public static void StepCloth(ref Vector3 velocity, ref Vector3 angularVelocity, float radius, float seconds)
        {
            if (radius <= 0 || seconds <= 0) return;
            velocity.y = 0;
            // Scene geometry is enlarged. Scale gravity as well as radius so
            // physical velocities, slide duration, and rolling distance agree in SI.
            float gravity = 9.81f * radius / RealRadius;
            Vector3 slip = ContactSlip(velocity, angularVelocity, radius);
            float speed = slip.magnitude;
            float remaining = seconds;
            if (speed > .00001f)
            {
                // For I=2mr²/5, relative slip decelerates at 7*mu*g/2.
                // Split the timestep exactly at the slide-to-roll transition.
                float slideTime = Mathf.Min(remaining, speed / (3.5f * SlidingFriction * gravity));
                Vector3 change = slip / speed * (SlidingFriction * gravity * slideTime);
                velocity -= change;
                angularVelocity += 2.5f / radius * Vector3.Cross(Vector3.up, change);
                remaining -= slideTime;
            }
            if (remaining > 0)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.zero, RollingFriction * gravity * remaining);
                Vector3 rolling = Vector3.Cross(Vector3.up, velocity) / radius;
                angularVelocity.x = rolling.x;
                angularVelocity.z = rolling.z;
            }
            // Spin about the vertical axis decays independently of forward rolling.
            // pooltool's u_sp/R = 4/9, with the solid-sphere 5/2 inertia factor.
            angularVelocity.y = Mathf.MoveTowards(angularVelocity.y, 0, (10f / 9f) * 9.81f * seconds);
        }

        public static Vector3 CueAngularImpulse(Vector3 direction, Vector2 contactPoint, float deltaSpeed, float radius)
        {
            if (radius <= 0) return Vector3.zero;
            direction.y = 0;
            direction.Normalize();
            // A 70%-radius limit keeps the cue tip inside the playable part of the ball.
            contactPoint = Vector2.ClampMagnitude(contactPoint, .7f);
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            Vector3 offset = radius * (right * contactPoint.x + Vector3.up * contactPoint.y);
            return 2.5f / (radius * radius) * Vector3.Cross(offset, direction * deltaSpeed);
        }
    }
}
