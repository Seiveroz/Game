// -----------------------------------------------------------------------------
//  MatchCamera.cs — the two ways to watch a match.
//
//    Broadcast : the television camera.  It sits high on the far touchline and
//                glides with the ball, the way a real match is filmed.
//    Player    : a camera behind the footballer you control, for actually playing.
//
//  V switches between them at any time.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Core;
using FootballLife.Football;
using FootballLife.Util;

namespace FootballLife.Match
{
    public class MatchCamera : MonoBehaviour
    {
        public enum Mode { Broadcast, Player }

        public Mode mode = Mode.Broadcast;

        [Header("Broadcast (TV) camera")]
        public float broadcastHeight = 26f;
        public float broadcastDistance = 52f;
        public float broadcastFov = 38f;
        [Tooltip("چقدر دوربین با توپ حرکت کند (۰ = ثابت، ۱ = دقیقا روی توپ)")]
        public float broadcastTrack = 0.62f;

        [Header("Player camera")]
        public float playerHeight = 4.6f;
        public float playerDistance = 11f;
        public float playerFov = 58f;
        public float playerLookAhead = 7f;

        [Header("Smoothing")]
        public float followSmooth = 4.5f;
        public float lookSmooth = 6f;
        public float fovSmooth = 5f;

        private Camera cam;
        private Vector3 velocity;
        private Vector3 lookPoint = Vector3.zero;
        private Transform subject;
        [Tooltip("توپ - برای اینکه دوربین همیشه بازی را دنبال کند")]
        public BallController ball;
        private float currentFov;
        private Vector3 smoothedFacing = Vector3.forward;

        public Transform Subject { get { return subject; } }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("MatchCamera");
                cam = go.AddComponent<Camera>();
                transform.position = go.transform.position;
            }
            currentFov = broadcastFov;
            cam.fieldOfView = broadcastFov;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 900f;
        }

        public void SetSubject(Transform t) { subject = t; }

        public void Toggle()
        {
            mode = mode == Mode.Broadcast ? Mode.Player : Mode.Broadcast;
            if (GameRoot.I != null && GameRoot.I.hud != null)
                GameRoot.I.hud.SetCameraLabel(mode == Mode.Broadcast
                    ? UI.Loc.T("دوربین تلویزیونی", "Broadcast camera")
                    : UI.Loc.T("دوربین بازیکن", "Player camera"));
        }

        private void LateUpdate()
        {
            if (cam == null) return;
            float dt = Time.unscaledDeltaTime;
            if (ball == null) ball = BallController.I;
            Vector3 ballPos = ball != null ? ball.transform.position : Vector3.zero;

            if (mode == Mode.Broadcast) UpdateBroadcast(ballPos, dt);
            else UpdatePlayerCam(ballPos, dt);
        }

        private void UpdateBroadcast(Vector3 ballPos, float dt)
        {
            float x = ballPos.x * broadcastTrack;
            float z = ballPos.z * 0.25f;
            Vector3 want = new Vector3(Mathf.Clamp(x, -34f, 34f), broadcastHeight, -broadcastDistance + z);
            velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-followSmooth * dt));
            transform.position = velocity;

            Vector3 look = new Vector3(Mathf.Clamp(ballPos.x * 0.75f, -40f, 40f), 1.6f, ballPos.z * 0.8f);
            lookPoint = Vector3.Lerp(lookPoint, look, 1f - Mathf.Exp(-lookSmooth * dt));
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);

            currentFov = Mathf.Lerp(currentFov, broadcastFov, 1f - Mathf.Exp(-fovSmooth * dt));
            cam.fieldOfView = currentFov;
        }

        private void UpdatePlayerCam(Vector3 ballPos, float dt)
        {
            if (subject == null)
            {
                if (GameRoot.I != null && GameRoot.I.humanPlayer != null) subject = GameRoot.I.humanPlayer.transform;
                else { UpdateBroadcast(ballPos, dt); return; }
            }

            Vector3 focus = subject.position;
            // face the way the player is running, but always keep the ball in view
            Vector3 toBall = MathX.Flat(ballPos - focus);
            Vector3 wishFace = toBall.sqrMagnitude > 1f ? toBall.normalized : subject.forward;
            Vector3 vel = Vector3.zero;
            PlayerMotor motor = subject.GetComponent<PlayerMotor>();
            if (motor != null) vel = MathX.Flat(motor.Velocity);
            if (vel.sqrMagnitude > 1.5f) wishFace = Vector3.Slerp(wishFace, vel.normalized, 0.65f);
            smoothedFacing = Vector3.Slerp(smoothedFacing, wishFace, 1f - Mathf.Exp(-5f * dt)).normalized;

            Vector3 wantPos = focus - smoothedFacing * playerDistance + Vector3.up * playerHeight;
            velocity = Vector3.Lerp(velocity, wantPos, 1f - Mathf.Exp(-followSmooth * dt));
            transform.position = velocity;

            Vector3 look = focus + Vector3.up * 1.4f + smoothedFacing * playerLookAhead * 0.25f;
            look = Vector3.Lerp(look, ballPos, 0.35f);
            lookPoint = Vector3.Lerp(lookPoint, look, 1f - Mathf.Exp(-lookSmooth * dt));
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);

            currentFov = Mathf.Lerp(currentFov, playerFov, 1f - Mathf.Exp(-fovSmooth * dt));
            cam.fieldOfView = currentFov;
        }
    }
}
