// -----------------------------------------------------------------------------
//  PlayerRig.cs — the 3D body of a footballer plus his animations.
//
//  WHY PROCEDURAL:  a fully imported rigged FBX + Animator per player is heavy to
//  set up and easy to break (missing avatar, wrong rig type, pink materials...).
//  Here the body is built from primitives and animated in code, so walking,
//  running, sprinting, kicking, heading, tackling and celebrating always work and
//  every animation is driven by the real simulation values (speed, kick power,
//  jump height...).  Drop-in FBX support is documented in Docs/ANIMATIONS.md.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Util;

namespace FootballLife.Football
{
    public class PlayerRig : MonoBehaviour
    {
        // ---- shared meshes (created once for all 22 players) --------------
        private static Mesh sphereMesh, capsuleMesh, boxMesh, quadMesh;
        private static Material skinMatA, skinMatB, skinMatC, bootMat, hairMat;

        public static void EnsureSharedMeshes()
        {
            if (sphereMesh != null) return;
            sphereMesh = GrabMesh(PrimitiveType.Sphere);
            capsuleMesh = GrabMesh(PrimitiveType.Capsule);
            boxMesh = GrabMesh(PrimitiveType.Cube);
            quadMesh = GrabMesh(PrimitiveType.Quad);
            skinMatA = ShaderKit.Lit(new Color(0.78f, 0.60f, 0.46f), 0.08f);
            skinMatB = ShaderKit.Lit(new Color(0.62f, 0.45f, 0.33f), 0.08f);
            skinMatC = ShaderKit.Lit(new Color(0.42f, 0.30f, 0.22f), 0.08f);
            bootMat = ShaderKit.Lit(new Color(0.06f, 0.06f, 0.08f), 0.45f);
            hairMat = ShaderKit.Lit(new Color(0.12f, 0.09f, 0.07f), 0.12f);
        }

        private static Mesh GrabMesh(PrimitiveType type)
        {
            GameObject tmp = GameObject.CreatePrimitive(type);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(tmp);
            return m;
        }

        // ---- bones ---------------------------------------------------------
        private Transform pelvis, torsoLow, torsoUp, neck, head, shoulders;
        private Transform upperArmL, foreArmL, upperArmR, foreArmR;
        private Transform thighL, shinL, footL, thighR, shinR, footR;
        private Transform shadow;

        private PlayerMotor motor;
        private PlayerEntity entity;

        // ---- animation state ------------------------------------------------
        private float phase;
        private float breathe;
        private float kickTimer, kickActionTime = 0.34f, kickPower;
        private bool kickLeft;
        private float headerTimer;
        private float stumbleTimer;
        private float tackleTimer;
        private bool celebrating;
        private float diveTimer;
        private Vector3 diveDir;
        private float armSpread = 1f;

        private float height = 1.8f;

        public void Build(PlayerEntity owner, Material shirt, Material shorts, Material socks, Material hair, bool goalkeeper)
        {
            EnsureSharedMeshes();
            entity = owner;
            motor = owner != null ? owner.GetComponent<PlayerMotor>() : null;
            height = entity != null ? entity.Attributes.height : 1.8f;

            float H = height;
            Color skin = PickSkin(entity);
            Material skinM = ShaderKit.Lit(skin, 0.08f);

            // ---- root / pelvis ------------------------------------------------
            pelvis = Bone("Pelvis", transform, new Vector3(0f, H * 0.53f, 0f));

            // ---- torso --------------------------------------------------------
            torsoLow = Bone("TorsoLow", pelvis, new Vector3(0f, H * 0.06f, 0f));
            Part("Hips", pelvis, boxMesh, shorts, new Vector3(0f, H * 0.015f, 0f), new Vector3(H * 0.24f, H * 0.14f, H * 0.17f));
            Part("Chest", torsoLow, capsuleMesh, shirt, new Vector3(0f, H * 0.10f, 0f), new Vector3(H * 0.235f, H * 0.16f, H * 0.15f));
            torsoUp = Bone("TorsoUp", torsoLow, new Vector3(0f, H * 0.16f, 0f));
            Part("ShoulderPad", torsoUp, capsuleMesh, shirt, new Vector3(0f, H * 0.015f, 0f), new Vector3(H * 0.25f, H * 0.07f, H * 0.15f));
            neck = Bone("Neck", torsoUp, new Vector3(0f, H * 0.06f, 0f));
            head = Bone("Head", neck, new Vector3(0f, H * 0.055f, 0f));
            Part("Skull", head, sphereMesh, skinM, new Vector3(0f, H * 0.045f, 0f), new Vector3(H * 0.125f, H * 0.145f, H * 0.13f));
            Part("Hair", head, sphereMesh, hair != null ? hair : hairMat, new Vector3(0f, H * 0.062f, -H * 0.008f), new Vector3(H * 0.128f, H * 0.115f, H * 0.132f));
            shoulders = Bone("Shoulders", torsoUp, new Vector3(0f, H * 0.03f, 0f));

            // ---- arms -----------------------------------------------------------
            float armY = H * 0.0f;
            upperArmL = Bone("UpperArmL", shoulders, new Vector3(-H * 0.13f, armY, 0f));
            Part("ArmL", upperArmL, capsuleMesh, shirt, new Vector3(0f, -H * 0.075f, 0f), new Vector3(H * 0.075f, H * 0.085f, H * 0.075f));
            foreArmL = Bone("ForeArmL", upperArmL, new Vector3(0f, -H * 0.155f, 0f));
            Part("ForArmL", foreArmL, capsuleMesh, skinM, new Vector3(0f, -H * 0.07f, 0f), new Vector3(H * 0.062f, H * 0.075f, H * 0.062f));
            Part("HandL", foreArmL, sphereMesh, skinM, new Vector3(0f, -H * 0.145f, 0f), new Vector3(H * 0.055f, H * 0.06f, H * 0.045f));

            upperArmR = Bone("UpperArmR", shoulders, new Vector3(H * 0.13f, armY, 0f));
            Part("ArmR", upperArmR, capsuleMesh, shirt, new Vector3(0f, -H * 0.075f, 0f), new Vector3(H * 0.075f, H * 0.085f, H * 0.075f));
            foreArmR = Bone("ForeArmR", upperArmR, new Vector3(0f, -H * 0.155f, 0f));
            Part("ForArmR", foreArmR, capsuleMesh, skinM, new Vector3(0f, -H * 0.07f, 0f), new Vector3(H * 0.062f, H * 0.075f, H * 0.062f));
            Part("HandR", foreArmR, sphereMesh, skinM, new Vector3(0f, -H * 0.145f, 0f), new Vector3(H * 0.055f, H * 0.06f, H * 0.045f));

            // ---- legs -----------------------------------------------------------
            thighL = Bone("ThighL", pelvis, new Vector3(-H * 0.062f, -H * 0.02f, 0f));
            Part("ThighMeshL", thighL, capsuleMesh, shorts, new Vector3(0f, -H * 0.115f, 0f), new Vector3(H * 0.10f, H * 0.13f, H * 0.10f));
            shinL = Bone("ShinL", thighL, new Vector3(0f, -H * 0.235f, 0f));
            Part("ShinMeshL", shinL, capsuleMesh, socks, new Vector3(0f, -H * 0.115f, 0f), new Vector3(H * 0.072f, H * 0.13f, H * 0.072f));
            footL = Bone("FootL", shinL, new Vector3(0f, -H * 0.235f, 0f));
            Part("BootL", footL, boxMesh, bootMat, new Vector3(0f, -H * 0.02f, H * 0.055f), new Vector3(H * 0.075f, H * 0.045f, H * 0.145f));

            thighR = Bone("ThighR", pelvis, new Vector3(H * 0.062f, -H * 0.02f, 0f));
            Part("ThighMeshR", thighR, capsuleMesh, shorts, new Vector3(0f, -H * 0.115f, 0f), new Vector3(H * 0.10f, H * 0.13f, H * 0.10f));
            shinR = Bone("ShinR", thighR, new Vector3(0f, -H * 0.235f, 0f));
            Part("ShinMeshR", shinR, capsuleMesh, socks, new Vector3(0f, -H * 0.115f, 0f), new Vector3(H * 0.072f, H * 0.13f, H * 0.072f));
            footR = Bone("FootR", shinR, new Vector3(0f, -H * 0.235f, 0f));
            Part("BootR", footR, boxMesh, bootMat, new Vector3(0f, -H * 0.02f, H * 0.055f), new Vector3(H * 0.075f, H * 0.045f, H * 0.145f));

            // ---- blob shadow ----------------------------------------------------
            GameObject sh = new GameObject("BlobShadow");
            sh.transform.SetParent(transform, false);
            MeshFilter mf = sh.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;
            MeshRenderer mr = sh.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ShaderKit.Transparent(new Color(0f, 0f, 0f, 0.32f));
            ShaderKit.SetShadows(mr, false, false);
            sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sh.transform.localScale = new Vector3(1.15f, 0.75f, 1f);
            shadow = sh.transform;

            if (goalkeeper) armSpread = 1.35f;

            // gloves for the keeper
            if (goalkeeper)
            {
                Material glove = ShaderKit.Lit(new Color(0.95f, 0.72f, 0.1f), 0.2f);
                Part("GloveL", foreArmL, sphereMesh, glove, new Vector3(0f, -H * 0.145f, 0f), new Vector3(H * 0.075f, H * 0.08f, H * 0.06f));
                Part("GloveR", foreArmR, sphereMesh, glove, new Vector3(0f, -H * 0.145f, 0f), new Vector3(H * 0.075f, H * 0.08f, H * 0.06f));
            }
        }

        private static Color PickSkin(PlayerEntity e)
        {
            float r = Random.value;
            if (r < 0.34f) return new Color(0.80f, 0.62f, 0.48f);
            if (r < 0.68f) return new Color(0.66f, 0.48f, 0.35f);
            return new Color(0.44f, 0.31f, 0.23f);
        }

        private Transform Bone(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private Transform Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            ShaderKit.SetShadows(mr, true, true);
            return go.transform;
        }

        // ------------------------------------------------------------------
        //  Animation triggers called by the gameplay systems
        // ------------------------------------------------------------------
        public void TriggerKick(float power, bool leftFoot)
        {
            kickTimer = kickActionTime;
            kickPower = Mathf.Clamp01(power);
            kickLeft = leftFoot;
        }

        public void TriggerHeader()
        {
            headerTimer = 0.42f;
        }

        public void TriggerStumble()
        {
            stumbleTimer = 0.9f;
        }

        public void TriggerTackle()
        {
            tackleTimer = 0.55f;
        }

        public void TriggerJump()
        {
            if (headerTimer < 0.05f) headerTimer = 0.38f;
        }

        public void SetCelebrating(bool value) { celebrating = value; }

        /// <summary>Goalkeeper dive — he throws his body towards 'dir'.</summary>
        public void TriggerDive(Vector3 dir, float duration = 0.85f)
        {
            diveDir = dir;
            diveDir.y = 0f;
            diveTimer = duration;
        }

        // ------------------------------------------------------------------
        //  Per frame animation
        // ------------------------------------------------------------------
        private void LateUpdate()
        {
            if (pelvis == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed = entity != null ? entity.Speed : 0f;
            float maxSpeed = entity != null ? Mathf.Max(1f, entity.MaxSpeed) : 7f;
            float s = Mathf.Clamp01(speed / maxSpeed);

            // cadence: about 1.8 m per stride -> believable footfalls
            float cadence = Mathf.Clamp(speed / 1.75f, 0f, 4.6f);
            phase += cadence * Mathf.PI * 2f * dt;
            if (phase > Mathf.PI * 2f) phase -= Mathf.PI * 2f;
            breathe += dt;

            if (kickTimer > 0f) kickTimer -= dt;
            if (headerTimer > 0f) headerTimer -= dt;
            if (stumbleTimer > 0f) stumbleTimer -= dt;
            if (tackleTimer > 0f) tackleTimer -= dt;
            if (diveTimer > 0f) diveTimer -= dt;

            float swing = Mathf.Sin(phase);
            float swing2 = Mathf.Sin(phase + Mathf.PI);

            // ---- legs ----------------------------------------------------------
            float legAmp = Mathf.Lerp(0f, 52f, s) + (s > 0.9f ? 12f : 0f);
            float kneeAmpL = Mathf.Lerp(0f, 62f, s);
            float thighLx = swing * legAmp * 0.5f;
            float thighRx = swing2 * legAmp * 0.5f;
            float shinLx = -Mathf.Max(0f, -swing2) * kneeAmpL - 6f;
            float shinRx = -Mathf.Max(0f, -swing) * kneeAmpL - 6f;

            // ---- arms counter swing --------------------------------------------
            float armAmp = Mathf.Lerp(4f, 42f, s);
            float armLx = swing2 * armAmp * 0.5f;
            float armRx = swing * armAmp * 0.5f;
            float armZ = Mathf.Lerp(72f, 62f, s) * (1f / Mathf.Max(0.9f, armSpread));
            float foreLx = -Mathf.Lerp(10f, 55f, s);
            float foreRx = -Mathf.Lerp(10f, 55f, s);

            // ---- body bob / lean ------------------------------------------------
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.035f * s;
            float lean = Mathf.Lerp(2f, 16f, s);
            float torsoTwist = Mathf.Sin(phase) * 7f * s;

            // idle breathing and small weight shifts
            float idle = 1f - s;
            float breatheY = Mathf.Sin(breathe * 1.6f) * 0.012f * idle;
            float idleSway = Mathf.Sin(breathe * 0.9f) * 3f * idle;

            // ---- kick action ------------------------------------------------------
            float kickX = 0f, kickShin = 0f, kickTorso = 0f;
            if (kickTimer > 0f)
            {
                float t = 1f - (kickTimer / kickActionTime);       // 0..1
                float wind = Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI * 0.5f);
                float strike = Mathf.Clamp01((t - 0.35f) / 0.35f);
                if (t < 0.35f)
                {
                    kickX = -28f * wind * (0.6f + 0.4f * kickPower);
                    kickShin = -55f * wind;
                }
                else
                {
                    kickX = Mathf.Lerp(-28f, 46f, strike) * (0.6f + 0.4f * kickPower);
                    kickShin = Mathf.Lerp(-55f, -6f, strike);
                }
                kickTorso = -6f * (1f - strike);
            }

            // ---- header action ------------------------------------------------------
            float headTilt = 0f, spineArch = 0f;
            if (headerTimer > 0f)
            {
                float t = 1f - headerTimer / 0.42f;
                float arch = Mathf.Sin(t * Mathf.PI);
                spineArch = -18f * arch;
                headTilt = 26f * Mathf.Sin(Mathf.Clamp01((t - 0.25f) / 0.75f) * Mathf.PI);
                armLx -= 35f * arch;
                armRx -= 35f * arch;
            }

            // ---- tackle / stumble / dive ---------------------------------------------
            float bodyPitch = 0f, bodyRoll = 0f;
            float tuck = 0f;
            if (tackleTimer > 0f)
            {
                float t = 1f - tackleTimer / 0.55f;
                bodyPitch = Mathf.Lerp(0f, -62f, Mathf.Clamp01(t * 2.4f));
                tuck = 45f * Mathf.Sin(t * Mathf.PI);
                thighRx -= 55f;
                shinRx = -20f;
            }
            if (stumbleTimer > 0f)
            {
                float t = 1f - stumbleTimer / 0.9f;
                bodyPitch = Mathf.Lerp(0f, -78f, Mathf.Clamp01(t * 2f));
                bodyRoll = Mathf.Sin(t * 6f) * 22f;
                armLx -= 60f; armRx -= 60f;
            }
            if (diveTimer > 0f)
            {
                float t = 1f - diveTimer / 0.85f;
                float k = Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI * 0.85f);
                bodyRoll = Mathf.Sign(Vector3.Dot(diveDir, transform.right)) * 78f * k;
                bodyPitch = -14f * k;
                armZ = 88f;
                armLx -= 20f; armRx -= 20f;
            }
            if (celebrating)
            {
                float c = Mathf.Sin(breathe * 7f);
                armZ = 96f;
                armLx = -150f + c * 12f;
                armRx = -150f + c * 12f;
                foreLx = -25f; foreRx = -25f;
                bob = Mathf.Abs(c) * 0.12f;
                bodyPitch = -6f;
            }

            // ---- goalkeeper ready stance ------------------------------------------------
            if (entity != null && entity.IsGoalkeeper && s < 0.35f && diveTimer <= 0f && kickTimer <= 0f)
            {
                armZ = 46f;
                armLx = -32f; armRx = -32f;
                foreLx = -68f; foreRx = -68f;
                bodyPitch = -12f;
                lean = -6f;
                thighLx -= 14f; thighRx -= 14f;
                shinLx -= 16f; shinRx -= 16f;
            }

            // ---- apply ------------------------------------------------------------------
            bool leftFoot = kickLeft;
            float targetThighL = thighLx + idleSway * 0.15f;
            float targetThighR = thighRx - idleSway * 0.15f;
            if (kickTimer > 0f)
            {
                if (leftFoot) targetThighL += kickX;
                else targetThighR += kickX;
            }

            Apply(thighL, targetThighL + tuck * 0.4f, 0f, 0f);
            Apply(thighR, targetThighR, 0f, 0f);
            Apply(shinL, kickTimer > 0f && leftFoot ? -Mathf.Abs(kickShin) : shinLx, 0f, 0f);
            Apply(shinR, kickTimer > 0f && !leftFoot ? -Mathf.Abs(kickShin) : shinRx, 0f, 0f);

            Apply(upperArmL, armLx, 0f, armZ);
            Apply(upperArmR, armRx, 0f, -armZ);
            Apply(foreArmL, foreLx, 0f, 0f);
            Apply(foreArmR, foreRx, 0f, 0f);

            pelvis.localPosition = new Vector3(0f, height * 0.53f + bob + breatheY + (celebrating ? 0.02f : 0f), 0f);
            pelvis.localRotation = Quaternion.Euler(bodyPitch, 0f, bodyRoll);
            torsoLow.localRotation = Quaternion.Euler(lean * 0.5f + spineArch * 0.6f, torsoTwist, 0f);
            torsoUp.localRotation = Quaternion.Euler(lean * 0.4f + spineArch * 0.4f, torsoTwist * 0.5f, 0f);
            neck.localRotation = Quaternion.Euler(-lean * 0.4f + headTilt * 0.4f, -torsoTwist * 0.4f, 0f);
            head.localRotation = Quaternion.Euler(headTilt * 0.6f, -torsoTwist * 0.5f, 0f);

            // shadow stays on the ground and fades when he jumps
            if (shadow != null)
            {
                float yo = motor != null ? motor.VerticalOffset : 0f;
                shadow.position = new Vector3(transform.position.x, 0.02f, transform.position.z);
                float k = Mathf.Clamp01(1f - yo * 1.4f);
                shadow.localScale = new Vector3(1.15f * Mathf.Lerp(0.7f, 1f, k), 0.75f * Mathf.Lerp(0.7f, 1f, k), 1f);
            }
        }

        private static void Apply(Transform t, float x, float y, float z)
        {
            if (t != null) t.localRotation = Quaternion.Euler(x, y, z);
        }
    }
}
