// -----------------------------------------------------------------------------
//  MathX.cs — small maths library used by the football AI: angles, prediction,
//  interception points and projectile solving (needed for passes, crosses and
//  lobbed through balls).
// -----------------------------------------------------------------------------
using UnityEngine;

namespace FootballLife.Util
{
    public static class MathX
    {
        public const float G = 9.81f;

        public static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }
        public static Vector2 XZ(Vector3 v) { return new Vector2(v.x, v.z); }

        public static float Dist2D(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float SqrDist2D(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        /// <summary>Signed horizontal angle (degrees, -180..180) from 'from' to 'to'.</summary>
        public static float SignedAngleXZ(Vector3 from, Vector3 to)
        {
            Vector3 a = Flat(from), b = Flat(to);
            if (a.sqrMagnitude < 1e-6f || b.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.SignedAngle(a, b, Vector3.up);
        }

        public static float AngleBetweenXZ(Vector3 a, Vector3 b)
        {
            Vector3 x = Flat(a), y = Flat(b);
            if (x.sqrMagnitude < 1e-6f || y.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.Angle(x, y);
        }

        /// <summary>Clamp a horizontal vector to the given length.</summary>
        public static Vector3 ClampXZ(Vector3 v, float maxLength)
        {
            Vector3 f = Flat(v);
            float m = f.magnitude;
            if (m <= maxLength || m < 1e-6f) return f;
            return f * (maxLength / m);
        }

        public static Vector3 Dir(Vector3 from, Vector3 to, float fallbackY = 0f)
        {
            Vector3 d = to - from;
            d.y = fallbackY;
            if (d.sqrMagnitude < 1e-8f) return Vector3.forward;
            return d.normalized;
        }

        /// <summary>Interpolate a steering direction with a turn rate limit (deg/sec).</summary>
        public static Vector3 Steer(Vector3 currentDir, Vector3 wantedDir, float maxTurnDegPerSec, float dt)
        {
            currentDir = Flat(currentDir).normalized;
            wantedDir = Flat(wantedDir).normalized;
            if (wantedDir.sqrMagnitude < 1e-6f) return currentDir;
            float ang = Vector3.Angle(currentDir, wantedDir);
            if (ang < 0.01f) return wantedDir;
            float step = Mathf.Min(1f, (maxTurnDegPerSec * dt) / ang);
            Vector3 r = Vector3.Slerp(currentDir, wantedDir, step);
            r.y = 0f;
            return r.normalized;
        }

        /// <summary>Move 'speed' smoothing (frame independent exponential approach).</summary>
        public static float Approach(float current, float target, float rate, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>
        /// Simple linear prediction: where will 'targetPos' be when a mover that
        /// starts at 'from' with 'speed' can reach the closest point of its path.
        /// Good enough for pass / interception targeting.
        /// </summary>
        public static Vector3 PredictIntercept(Vector3 from, float speed, Vector3 targetPos, Vector3 targetVel, float maxTime = 3f)
        {
            Vector3 p = targetPos;
            for (int i = 0; i < 6; i++)
            {
                float t = Mathf.Min(maxTime, Dist2D(from, p) / Mathf.Max(0.5f, speed));
                p = targetPos + Flat(targetVel) * t;
            }
            return p;
        }

        /// <summary>Time needed for a player to cover the distance to a point.</summary>
        public static float TimeToReach(Vector3 from, Vector3 to, float speed)
        {
            return Dist2D(from, to) / Mathf.Max(0.2f, speed);
        }

        /// <summary>
        /// Solve the launch angle that makes a projectile of the given speed hit
        /// the target. Returns false when the target is out of range.
        /// 'useHighArc' selects the lobbed solution (crosses / chips).
        /// </summary>
        public static bool SolveLaunchAngle(Vector3 from, Vector3 to, float speed, float gravity, bool useHighArc, out float angleDeg)
        {
            angleDeg = 0f;
            Vector3 d = to - from;
            float x = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            float y = d.y;
            float v2 = speed * speed;
            float g = Mathf.Max(0.01f, gravity);
            float root = v2 * v2 - g * (g * x * x + 2f * y * v2);
            if (x < 0.05f)
            {
                angleDeg = useHighArc ? 75f : 45f;
                return true;
            }
            if (root < 0f)
            {
                // Out of range: aim at the maximum range angle for this speed.
                angleDeg = Mathf.Atan(v2 / (g * x)) * Mathf.Rad2Deg;
                return false;
            }
            float t = Mathf.Sqrt(root);
            float a = useHighArc ? (v2 + t) : (v2 - t);
            angleDeg = Mathf.Atan2(a, g * x) * Mathf.Rad2Deg;
            angleDeg = Mathf.Clamp(angleDeg, 2f, 80f);
            return true;
        }

        /// <summary>Random point inside a horizontal circle.</summary>
        public static Vector3 RandomInCircle(float radius)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            return new Vector3(r.x, 0f, r.y);
        }

        /// <summary>Deterministic pseudo random in [-1,1] from an int seed.</summary>
        public static float Hash01(int a, int b)
        {
            int h = a * 73856093 ^ b * 19349663;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
        }

        /// <summary>Remap a value from one range to another (unclamped).</summary>
        public static float Remap(float v, float a0, float a1, float b0, float b1)
        {
            if (Mathf.Approximately(a1, a0)) return b0;
            return b0 + (v - a0) * (b1 - b0) / (a1 - a0);
        }

        public static float Remap01(float v, float a0, float a1)
        {
            return Mathf.Clamp01(Remap(v, a0, a1, 0f, 1f));
        }

        /// <summary>Smooth bell curve, 1 at center, 0 at edges.</summary>
        public static float Bell(float v, float center, float halfWidth)
        {
            float t = Mathf.Abs(v - center) / Mathf.Max(0.0001f, halfWidth);
            return Mathf.Clamp01(1f - t * t);
        }
    }
}
