// -----------------------------------------------------------------------------
//  Rb.cs  —  Rigidbody / Physics helpers that work on BOTH Unity 2022 LTS and
//             Unity 6 (6000.x).  Unity 6 renamed several Rigidbody members
//             (velocity -> linearVelocity, drag -> linearDamping) and the
//             PhysicMaterial class -> PhysicsMaterial.  These wrappers hide
//             all of that so the rest of the project never breaks.
// -----------------------------------------------------------------------------
using UnityEngine;

#if UNITY_6000_0_OR_NEWER
using PMaterial = UnityEngine.PhysicsMaterial;
#else
using PMaterial = UnityEngine.PhysicMaterial;
#endif

namespace FootballLife.Util
{
    public static class Rb
    {
        /// <summary>Read a rigidbody velocity in a version safe way.</summary>
        public static Vector3 Velocity(Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        /// <summary>Write a rigidbody velocity in a version safe way.</summary>
        public static void SetVelocity(Rigidbody rb, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }

        public static void SetDrag(Rigidbody rb, float value)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = value;
#else
            rb.drag = value;
#endif
        }

        public static void SetAngularDrag(Rigidbody rb, float value)
        {
#if UNITY_6000_0_OR_NEWER
            rb.angularDamping = value;
#else
            rb.angularDrag = value;
#endif
        }

        /// <summary>Create a material used by colliders (bounce / friction).</summary>
        public static PMaterial MakeMaterial(float dynamicFriction, float staticFriction, float bounciness)
        {
            PMaterial m = new PMaterial();
            m.dynamicFriction = dynamicFriction;
            m.staticFriction = staticFriction;
            m.bounciness = bounciness;
            m.frictionCombine = PMaterial.CombineMode.Multiply;
            m.bounceCombine = PMaterial.CombineMode.Maximum;
            return m;
        }

        /// <summary>Add a rigidbody that is fully controlled by scripting (players).</summary>
        public static Rigidbody AddKinematic(GameObject go)
        {
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            return rb;
        }
    }
}
