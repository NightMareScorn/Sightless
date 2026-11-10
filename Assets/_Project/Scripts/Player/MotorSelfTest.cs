using System.Collections;
using System.Globalization;
using UnityEngine;

namespace Sightless.Player
{
    /// <summary>
    /// Scripted run of the real motor in a player build, for run-and-observe evidence.
    /// Does nothing unless the player is started with <c>--motor-selftest</c>. Then it
    /// drives the first <see cref="PlayerMotor"/> found: full jump, jump + double jump,
    /// run from rest and stop; logs measured heights and times to the player log, takes a
    /// screenshot at the double-jump apex when <c>--screenshot &lt;absolute path&gt;</c> is
    /// given, and quits when done.
    /// </summary>
    public sealed class MotorSelfTest : MonoBehaviour
    {
        private const string ARG_ENABLE = "--motor-selftest";
        private const string ARG_SCREENSHOT = "--screenshot";
        private const int MAX_STEPS = 600;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!HasArg(ARG_ENABLE)) return;
            var motor = FindAnyObjectByType<PlayerMotor>();
            if (motor == null)
            {
                Debug.LogError("[MotorSelfTest] no PlayerMotor in the scene.");
                Application.Quit(1);
                return;
            }

            var debugInput = motor.GetComponent<MotorDebugInput>();
            if (debugInput != null) debugInput.enabled = false;
            motor.gameObject.AddComponent<MotorSelfTest>();
        }

        private IEnumerator Start()
        {
            var motor = GetComponent<PlayerMotor>();
            var body = GetComponent<Rigidbody2D>();
            var wait = new WaitForFixedUpdate();
            float dt = Time.fixedDeltaTime;
            PlayerMovementConfig cfg = motor.Config;

            Log($"config: g={cfg.Gravity:F2} v0={cfg.JumpVelocity:F2} v2={cfg.DoubleJumpVelocity:F2} dt={dt:F4}");

            for (int i = 0; i < MAX_STEPS && !motor.IsGrounded; i++) yield return wait;
            for (int i = 0; i < 30; i++) yield return wait;

            // 1. Full jump, button held throughout.
            float y0 = body.position.y;
            float peak = y0;
            int peakStep = 0;
            motor.SetJumpHeld(true);
            motor.PressJump();
            for (int step = 1; step <= MAX_STEPS; step++)
            {
                yield return wait;
                if (body.position.y > peak) { peak = body.position.y; peakStep = step; }
                if (step > 1 && motor.IsGrounded) break;
            }
            Log($"full jump: apex {peak - y0:F3} u after {peakStep * dt:F3} s (GDD 2.1: 3.5 u, 0.38 s)");
            float singleApex = peak - y0;

            motor.SetJumpHeld(false);
            for (int i = 0; i < 20; i++) yield return wait;

            // 2. Jump, then double jump at the apex.
            y0 = body.position.y;
            peak = y0;
            motor.SetJumpHeld(true);
            motor.PressJump();
            for (int i = 0; i < MAX_STEPS; i++)
            {
                yield return wait;
                if (motor.Velocity.y <= 0f) break;
            }
            float firstApex = body.position.y - y0;
            motor.PressJump();
            bool shot = false;
            for (int step = 1; step <= MAX_STEPS; step++)
            {
                yield return wait;
                if (body.position.y > peak) peak = body.position.y;
                if (!shot && step > 2 && motor.Velocity.y <= 0f)
                {
                    shot = true;
                    string path = GetArg(ARG_SCREENSHOT);
                    if (!string.IsNullOrEmpty(path)) ScreenCapture.CaptureScreenshot(path);
                }
                if (step > 1 && motor.IsGrounded) break;
            }
            Log($"double jump: total apex {peak - y0:F3} u, extra {peak - y0 - firstApex:F3} u over first apex (GDD 2.1: +2.5 u)");

            motor.SetJumpHeld(false);
            for (int i = 0; i < 20; i++) yield return wait;

            // 3. Run from rest to top speed, then release.
            motor.SetMoveInput(1f);
            int accelSteps = 0;
            for (; accelSteps < MAX_STEPS && motor.Velocity.x < cfg.MaxRunSpeed - 1e-3f; accelSteps++) yield return wait;
            for (int i = 0; i < 6; i++) yield return wait;
            motor.SetMoveInput(0f);
            int stopSteps = 0;
            for (; stopSteps < MAX_STEPS && motor.Velocity.x > 1e-3f; stopSteps++) yield return wait;
            Log($"run: top speed {cfg.MaxRunSpeed:F1} u/s after {accelSteps * dt:F3} s, stop after {stopSteps * dt:F3} s (GDD 2.1: 0.075 s / 0.05 s)");

            bool ok = Mathf.Abs(singleApex - cfg.JumpHeight) < 0.15f;
            Log($"done: {(ok ? "PASS" : "CHECK full-jump apex")}");

            for (int i = 0; i < 10; i++) yield return null; // let the screenshot flush
            Application.Quit(0);
        }

        private static void Log(System.FormattableString message) =>
            Debug.Log("[MotorSelfTest] " + message.ToString(CultureInfo.InvariantCulture));

        private static bool HasArg(string name)
        {
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (arg == name) return true;
            return false;
        }

        private static string GetArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
