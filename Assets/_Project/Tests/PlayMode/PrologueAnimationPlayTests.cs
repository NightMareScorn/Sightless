using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.Prologue;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Sightless.Tests.PlayMode
{
    /// <summary>
    /// ART-05 evidence run in Play mode on the built Prologue scene (explicit: about a minute, needs an audio device for
    /// the dsp clock, so CI does not run it). Any error or exception logged fails it (Unity Test Framework).
    /// <list type="number">
    /// <item>Smoke: each beat 1…8 started with the debug jump and left to run 3 s.</item>
    /// <item>The Elder walking after the Disciple, pushed back, fallen (the director's own ElderActor calls).</item>
    /// <item>Each enemy released next to the Disciple on the floor of arena A: its first Tell frame must come on the first
    /// frame at or after Tell 1, its first Attack frame on the first frame at or after the strip's start (T, or Tell 2 for
    /// the Dart Thrower); then killed (its own direct-damage path) and its death body shown.</item>
    /// </list>
    /// Images go to production/qa/evidence/art-05-play-*.png. Run:
    /// <c>-runTests -testPlatform PlayMode -testFilter Sightless.Tests.PlayMode.PrologueAnimationPlayTests</c>.
    /// </summary>
    public class PrologueAnimationPlayTests
    {
        private const int WIDTH = 1280, HEIGHT = 720;
        private const float VIEW = 2.5f;
        // One frame late at most (the driver runs in LateUpdate after the clock moved), plus the dsp clock's step.
        private const double FRAME_SLACK = 0.035;

        private PrologueDirector _director;
        private PlayerMotor _motor;
        private PlayerHealth _health;
        private float _groundY;

        [UnityTest, Explicit("Evidence run (about a minute, needs audio): run it by name.")]
        public IEnumerator Prologue_AnimationsFollowTheCode()
        {
            yield return SceneManager.LoadSceneAsync("Prologue", LoadSceneMode.Single);
            yield return new WaitForSeconds(1f);
            _director = Object.FindFirstObjectByType<PrologueDirector>();
            _motor = Object.FindFirstObjectByType<PlayerMotor>();
            _health = Object.FindFirstObjectByType<PlayerHealth>();
            Assert.IsNotNull(_director, "director");
            _groundY = _director.Layout.groundFeetY;

            // 1. Smoke through the beats.
            for (int beat = 1; beat <= 8; beat++)
            {
                _director.JumpTo(beat);
                yield return new WaitForSeconds(3f);
            }

            // 2. The Elder.
            _director.JumpTo(1);
            yield return new WaitForSeconds(0.5f);
            _director.enabled = false;
            var elder = Object.FindFirstObjectByType<ElderActor>();
            var elderDriver = elder.GetComponent<ElderAnimationDriver>();
            elder.Follow();
            _motor.Teleport(new Vector2(elder.transform.position.x + 8f, _groundY + 0.01f));
            yield return WaitFor(() => elderDriver.Shown == ElderAnim.Walk, 3f, "Elder walks");
            yield return new WaitForSeconds(0.25f);
            Capture("art-05-play-elder-walk.png", elder.transform.position);

            elder.Hold(elder.transform.position.x);
            yield return WaitFor(() => elderDriver.Shown != ElderAnim.Walk, 5f, "Elder stops (Idle, or Talk while a line is up)");
            elder.PushBack(1f, -1);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(ElderAnim.Pushed, elderDriver.Shown, "pushed");
            Capture("art-05-play-elder-pushed.png", elder.transform.position);

            elder.Fall();
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(ElderAnim.Fall, elderDriver.Shown, "fallen");
            Assert.IsFalse(elder.GetComponentInChildren<SpriteRenderer>().flipX, "lying head to the left, as drawn");
            Capture("art-05-play-elder-fall.png", elder.transform.position);
            elder.StandUp();

            // The burnt beam at its own size (scale 1), lying where it lands in beat 7.
            var beam = (GameObject)typeof(PrologueDirector)
                .GetField("beam", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_director);
            var beamFeet = new Vector3(_director.Layout.elderLeadX, _groundY, 0f);
            beam.transform.position = beamFeet;
            beam.SetActive(true);
            Assert.AreEqual(Vector3.one, beam.GetComponentInChildren<SpriteRenderer>().transform.localScale, "beam scale 1");
            yield return null;
            Capture("art-05-play-beam-native.png", beamFeet);
            beam.SetActive(false);

            // 3. The enemies, one at a time, on the floor of arena A.
            typeof(PrologueDirector).GetField("_comboHeld", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_director, false);
            float x = _director.Layout.arenaACentreX;
            elder.Place(x - 6f);
            foreach (string field in new[] { "saber", "spearman", "dartThrower" })
            {
                var enemy = (RhythmEnemy)typeof(PrologueDirector)
                    .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_director);
                float gap = enemy is DartThrower ? 5f : 2f;
                yield return EnemyRun(enemy, field, new Vector2(x, _groundY), gap);
            }
        }

        private IEnumerator EnemyRun(RhythmEnemy enemy, string label, Vector2 player, float gap)
        {
            _health.RefillAll();
            _motor.Teleport(player + new Vector2(0f, 0.01f));
            var at = new Vector3(player.x + gap, _groundY, 0f);
            enemy.ResetToStart(at);
            enemy.SetHeld(false);
            var driver = enemy.GetComponent<EnemyAnimationDriver>();
            bool thrown = enemy is DartThrower;

            // First Tell frame against Tell 1.
            yield return WaitFor(() => driver.Shown == EnemyAnim.Tell, 12f, $"{label} tells");
            IncomingAttack a = enemy.LiveAttackCount > 0 ? enemy.LiveAttackAt(0) : null;
            Assert.IsNotNull(a, $"{label}: an attack is live during the Tell");
            double tell1 = a.ActiveTime - a.LeadTime;
            double late = driver.ShownSince - tell1;
            Debug.Log($"[ART-05 play] {label}: first Tell frame {late * 1000:0} ms after Tell 1 (frame {Time.deltaTime * 1000:0} ms).");
            Assert.That(late, Is.InRange(-1e-6, Time.deltaTime + FRAME_SLACK), $"{label}: Tell starts with Tell 1");
            yield return new WaitForSeconds(0.6f);
            Capture($"art-05-play-{label}-tell.png", at);

            // First Attack frame against T (or Tell 2 for thrown darts).
            double attackStart = a.ActiveTime - (thrown ? enemy.Attack.Tell2OffsetSeconds : 0.0);
            yield return WaitFor(() => driver.Shown == EnemyAnim.Attack, 3f, $"{label} attacks");
            late = driver.ShownSince - attackStart;
            Debug.Log($"[ART-05 play] {label}: first Attack frame {late * 1000:0} ms after its start (frame {Time.deltaTime * 1000:0} ms).");
            Assert.That(late, Is.InRange(-1e-6, Time.deltaTime + FRAME_SLACK), $"{label}: Attack starts on time");
            Capture($"art-05-play-{label}-attack.png", at);
            if (thrown) yield return ThrownDarts((DartThrower)enemy, a);

            yield return new WaitForSeconds(0.4f);
            typeof(RhythmEnemy).GetMethod("TakeDirectDamage", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(enemy, new object[] { 9999 });
            yield return new WaitForSeconds(0.8f);
            Assert.IsFalse(enemy.gameObject.activeSelf, $"{label} dead");
            Capture($"art-05-play-{label}-death.png", at);

            // The body: full alpha through the Death clip, fading after it, gone ~2 s later; a reset hides it at once.
            var body = (Animator)typeof(EnemyAnimationDriver)
                .GetField("deathBody", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(driver);
            var fade = body.GetComponent<CorpseFade>();
            Assert.IsNotNull(fade, $"{label}: the body fades");
            var bodySprite = body.GetComponent<SpriteRenderer>();
            yield return WaitFor(() => bodySprite.color.a <= 0.5f, 4f, $"{label} body half faded");
            Assert.IsTrue(body.gameObject.activeSelf, $"{label}: body still shown mid-fade");
            Capture($"art-05-play-{label}-corpse-fading.png", at);
            if (thrown)
            {
                enemy.ResetToStart(at + new Vector3(30f, 0f, 0f));
                enemy.SetHeld(true);
                Assert.IsFalse(body.gameObject.activeSelf, $"{label}: a reset hides the body at once");
            }
            else
            {
                yield return WaitFor(() => !body.gameObject.activeSelf, 1.5f, $"{label} body gone after the fade");
            }
        }

        /// <summary>
        /// The thrown volley: shown from Tell 2 (checked with the Attack frame), along the line to the Disciple, gone from T.
        /// </summary>
        private IEnumerator ThrownDarts(DartThrower thrower, IncomingAttack a)
        {
            var thrownDarts = (Transform)typeof(DartThrower)
                .GetField("thrownVisual", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(thrower);
            Assert.IsNotNull(thrownDarts, "the Dart Thrower has a thrown-darts visual");
            Assert.IsTrue(thrownDarts.gameObject.activeSelf, "thrown darts shown from Tell 2");
            var reflected = (Transform)typeof(DartThrower)
                .GetField("dartVisual", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(thrower);
            Assert.IsFalse(reflected.gameObject.activeSelf, "never two volleys at once");
            float startX = thrownDarts.position.x;
            double mid = a.ActiveTime - thrower.Attack.Tell2OffsetSeconds * 0.5;
            yield return WaitFor(() => thrower.GameTime >= mid, 1f, "thrown darts halfway");
            Assert.IsTrue(thrownDarts.gameObject.activeSelf, "thrown darts still flying before T");
            Assert.Less(Mathf.Abs(thrownDarts.position.x - _motor.transform.position.x),
                Mathf.Abs(startX - _motor.transform.position.x), "thrown darts fly toward the Disciple");
            Capture("art-05-play-dartThrower-flight.png", (thrownDarts.position + _motor.transform.position) * 0.5f);
            yield return WaitFor(() => thrower.GameTime >= a.ActiveTime, 1f, "T");
            yield return null; // the thrower's Update after T
            Assert.IsFalse(thrownDarts.gameObject.activeSelf, "thrown darts gone at T");
        }

        private static IEnumerator WaitFor(System.Func<bool> done, float seconds, string what)
        {
            float until = Time.time + seconds;
            while (!done())
            {
                if (Time.time > until) Assert.Fail($"Timed out: {what}");
                yield return null;
            }
        }

        /// <summary>Renders the world around <paramref name="feet"/> to production/qa/evidence (UI not included).</summary>
        private static void Capture(string fileName, Vector3 feet)
        {
            string path = Path.Combine(Application.dataPath, "..", "production", "qa", "evidence", fileName);
            if (File.Exists(path))
            {
                // Retained evidence is never overwritten; delete a file to capture it again.
                Debug.Log($"[ART-05 play] {fileName} exists, kept.");
                return;
            }
            var camGo = new GameObject("EvidenceCamera");
            var rt = new RenderTexture(WIDTH, HEIGHT, 24, RenderTextureFormat.ARGB32);
            try
            {
                camGo.transform.position = new Vector3(feet.x, feet.y + 1.2f, -10f);
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = VIEW;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(0x0d, 0x0c, 0x16, 0xff);
                cam.targetTexture = rt;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else cam.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, WIDTH, HEIGHT), 0, 0);
                tex.Apply();
                RenderTexture.active = previous;
                string dir = Path.Combine(Application.dataPath, "..", "production", "qa", "evidence");
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.Destroy(tex);
            }
            finally
            {
                Object.Destroy(camGo);
                rt.Release();
                Object.Destroy(rt);
            }
        }
    }
}
