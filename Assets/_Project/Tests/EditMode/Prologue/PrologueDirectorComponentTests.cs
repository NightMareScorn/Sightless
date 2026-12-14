using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.Prologue;
using Sightless.Tests.Combat;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Prologue
{
    /// <summary>
    /// LD-01 step 8 with the real components and the committed dialogue database on a fake clock (Unity callbacks run by
    /// reflection): the director starts beat 1 with its sequence, is the player's respawn point, turns an arena's walls on,
    /// counts a sequence replaced by something else as ended, queues a second one behind the first, and the config asset
    /// carries the spec values. Fix 1: a real Saber Bandit runs into arena A held (not a target) and is released 1.5 u from
    /// the Disciple; a Disciple near the right wall walks to x 68 with the controls locked before the Spearman comes.
    /// </summary>
    public class PrologueDirectorComponentTests
    {
        private const double T = 300.0;
        private const string DATA = "Assets/_Project/Data/";

        private readonly List<Object> _objects = new List<Object>();
        private FakeClock _clock;
        private double _now;
        private CombatDirector _combat;
        private DialogueRunner _runner;
        private PlayerHealth _health;
        private GameObject _player;
        private GameObject _wallsA;
        private PrologueDirector _director;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T);
            _now = T;
            _player = Make("Player");
            _combat = Make("Combat").AddComponent<CombatDirector>();
            Assign(_combat, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_combat, "player", _player.transform);
            _combat.Initialize(_clock);

            var healthConfig = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(healthConfig);
            _health = _player.AddComponent<PlayerHealth>();
            Assign(_health, "config", healthConfig);
            Assign(_health, "combat", _combat);
            Call(_health, "Awake");
            Call(_health, "OnEnable");

            GameObject dialogue = Make("Dialogue");
            _runner = dialogue.AddComponent<DialogueRunner>();
            Assign(_runner, "database", Load<DialogueDatabase>("Dialogue/DialogueDatabase.asset"));
            Assign(_runner, "config", Load<DialogueConfig>("Config/DialogueConfig.asset"));
            Assign(_runner, "health", _health);
            _runner.SetClock(() => _now);
            Call(_runner, "Awake");
            Call(_runner, "OnEnable");
            _runner.StopAll();

            _wallsA = Make("Walls A");
            _wallsA.SetActive(false);

            _director = Make("Prologue").AddComponent<PrologueDirector>();
            Assign(_director, "config", Load<PrologueConfig>("Config/PrologueConfig.asset"));
            Assign(_director, "combat", _combat);
            Assign(_director, "runner", _runner);
            Assign(_director, "health", _health);
            Assign(_director, "player", _player.transform);
            var so = new SerializedObject(_director);
            SerializedProperty walls = so.FindProperty("arenaWalls");
            walls.arraySize = 1;
            walls.GetArrayElementAtIndex(0).FindPropertyRelative("arena").intValue = (int)PrologueArena.A;
            walls.GetArrayElementAtIndex(0).FindPropertyRelative("walls").objectReferenceValue = _wallsA;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(_director, "Awake");
            Call(_director, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null) Call(_director, "OnDisable");
            if (_runner != null) Call(_runner, "OnDisable");
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        [Test]
        public void Start_BeatOne_PlaysTheYardSequence()
        {
            Call(_director, "Start");

            Assert.AreEqual(1, _director.Model.Beat);
            Assert.AreEqual(PrologueBeatModel.KEY_YARD, _director.PlayingKey);
        }

        [Test]
        public void RespawnPoint_IsTheBeatsPoint()
        {
            Call(_director, "Start");
            _director.JumpTo(4);

            Assert.IsTrue(_director.TryGetRespawnPoint(out Vector2 feet));
            Assert.AreEqual(_director.Layout.RespawnPoint(4), feet);
        }

        [Test]
        public void JumpToBeatTwo_MovesThePlayerIntoArenaA_WallsOn()
        {
            Call(_director, "Start");

            _director.JumpTo(2);
            _director.Step();

            Assert.AreEqual(_director.Layout.RespawnPoint(2).x, _player.transform.position.x, 1e-4f);
            Assert.AreEqual(PrologueArena.A, _director.Model.LockedArena);
            Assert.IsTrue(_wallsA.activeSelf);
            Assert.IsTrue(_director.WallsOn(PrologueArena.A));
        }

        [Test]
        public void SequenceReplacedByAnotherBox_CountsAsEnded()
        {
            Call(_director, "Start");
            Assert.AreEqual(PrologueBeatModel.KEY_YARD, _director.PlayingKey);

            Assert.IsTrue(_runner.PlaySequence(new[] { "H1-01" }));

            Assert.IsNull(_director.PlayingKey);
        }

        [Test]
        public void JumpTo_StopsTheBoxAndClearsTheQueue()
        {
            Call(_director, "Start");

            _director.JumpTo(3);

            Assert.AreEqual(0, _director.QueuedSequences);
            Assert.AreNotEqual(PrologueBeatModel.KEY_YARD, _director.PlayingKey, "beat 1's sequence was stopped");
            Assert.AreEqual(3, _director.Model.Beat);
        }

        private const double FRAME = 1.0 / 60.0;

        private void Frames(double seconds)
        {
            for (double s = 0.0; s < seconds - 1e-9; s += FRAME)
            {
                _clock.Now += FRAME;
                _now = _clock.Now;
                _director.Step();
            }
        }

        [Test]
        public void SaberRunsIn_HeldAndNotATargetWhileRunning_ReleasedOneAndAHalfAway()
        {
            var saber = Make("Saber Bandit").AddComponent<SaberBandit>();
            saber.transform.position = new Vector3(_director.Layout.saberEntryX, 1f, 0f);
            Assign(saber, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(saber, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(saber, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(saber, "combat", _combat);
            var so = new SerializedObject(saber);
            so.FindProperty("held").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(saber, "Awake");
            Call(saber, "OnEnable");
            Call(saber, "Start");
            Assign(_director, "saber", saber);
            Call(_director, "Awake"); // picks up the saber and its spawn

            _director.JumpTo(2);
            _director.Step();
            Assert.AreEqual(PrologueEnemy.Saber, _director.EnteringEnemy);
            float last = saber.transform.position.x;
            for (int i = 0; i < 60 * 5 && _director.EnteringEnemy.HasValue; i++)
            {
                CollectionAssert.DoesNotContain(_combat.Targets, saber, "a Strike passes through while it runs");
                Assert.IsTrue(saber.IsHeld);
                Frames(FRAME);
                Assert.LessOrEqual(saber.transform.position.x, last + 1e-4f, "runs left");
                last = saber.transform.position.x;
            }

            Assert.IsNull(_director.EnteringEnemy, "arrived");
            Assert.AreEqual(_player.transform.position.x + 1.5f, saber.transform.position.x, 1e-3f);
            Assert.IsFalse(saber.IsHeld, "released for its Tell 1 once");
            CollectionAssert.Contains(_combat.Targets, saber);
        }

        [Test]
        public void SaberRunsIn_ThenStandsStill_AndStartsAComboOnlyWithThePlayerInReach()
        {
            // Arrange (DEV-25 F): the beat 2 Saber has no EnemyAi; it runs in and arrives 1.5 u from the Disciple.
            var saber = Make("Saber Bandit").AddComponent<SaberBandit>();
            saber.transform.position = new Vector3(_director.Layout.saberEntryX, 1f, 0f);
            Assign(saber, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(saber, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(saber, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(saber, "combat", _combat);
            var so = new SerializedObject(saber);
            so.FindProperty("held").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            Call(saber, "Awake");
            Call(saber, "OnEnable");
            Call(saber, "Start");
            Assign(_director, "saber", saber);
            Call(_director, "Awake");
            _director.JumpTo(2);
            _director.Step();
            for (int i = 0; i < 60 * 5 && _director.EnteringEnemy.HasValue; i++) Frames(FRAME);
            Assert.IsNull(_director.EnteringEnemy, "arrived");
            Assert.IsNull(saber.GetComponent<EnemyAi>());
            float arrivedX = saber.transform.position.x;
            Assert.IsTrue(saber.PlayerInStartRange, "arrives inside its reach");

            // Act: the Disciple backs off 8 u; time passes.
            _player.transform.position = new Vector3(arrivedX - 8f, 1f, 0f);
            for (int i = 0; i < 60 * 6; i++)
            {
                Frames(FRAME);
                Call(saber, "Update");
            }

            // Assert: it stayed where it arrived, and planned nothing while the player was out of reach.
            Assert.AreEqual(arrivedX, saber.transform.position.x, 1e-4f);
            Assert.IsFalse(saber.PlayerInStartRange);
            Assert.AreEqual(0, saber.LiveAttackCount);
        }

        [Test]
        public void SpearmanDue_DiscipleNearTheRightWall_WalksToSixtyEight_ControlsLockedMeanwhile()
        {
            Call(_director, "Start");
            _director.JumpTo(3);
            _director.Step();
            _player.transform.position = new Vector3(74f, 1f, 0f);
            _director.Step();

            _director.Model.OnEnemyDied(PrologueEnemy.Saber);
            _director.Model.OnSequenceFinished(PrologueBeatModel.KEY_SABER_DEAD);
            _director.Step();
            Assert.IsTrue(_director.DiscipleWalking);
            Assert.IsTrue(_director.LocksControls);
            Assert.IsTrue(_health.ControlsLocked);

            Frames(1.0);
            Assert.AreEqual(71f, _player.transform.position.x, 0.06f, "3 u/s");
            Assert.IsTrue(_director.LocksControls);
            Frames(1.5);

            Assert.IsFalse(_director.DiscipleWalking);
            Assert.AreEqual(_director.Layout.arenaACentreX, _player.transform.position.x, 1e-4f);
            Assert.IsFalse(_director.LocksControls, "controls back before the Spearman runs in");
            Assert.AreEqual(4, _director.Model.Beat);
        }

        [Test]
        public void HallScene_DiscipleAt147UnderTheBeam_ElderPushedTo149Point5_ControlsLockedThenBack()
        {
            var elder = Make("Elder").AddComponent<ElderActor>();
            Assign(elder, "config", Load<PrologueConfig>("Config/PrologueConfig.asset"));
            Call(elder, "Awake");
            Assign(_director, "elder", elder);
            var beam = Make("Fallen beam");
            beam.SetActive(false);
            Assign(_director, "beam", beam);
            Call(_director, "Start");

            _director.JumpTo(7); // feet 139, Elder 137: the hall locks
            _director.Step();
            Assert.IsTrue(_director.LocksControls, "the beat's own lock");
            Assert.IsTrue(_director.ElderLeading);
            Assert.AreEqual(PrologueBeatModel.KEY_ROOF_LEAD, _director.PlayingKey);

            bool sawBeamHit = false;
            for (int i = 0; i < 60 * 12 && !sawBeamHit; i++)
            {
                _clock.Now += FRAME;
                _now = _clock.Now;
                _runner.Step(_now, false, 0f);
                elder.Step((float)FRAME);
                _director.Step();
                if (_director.Kneeling)
                {
                    sawBeamHit = true;
                    Assert.AreEqual(147f, _player.transform.position.x, 1e-3f, "the Disciple stands where the Elder stood");
                    Assert.AreEqual(149.5f, elder.transform.position.x, 1e-3f, "the Elder pushed 2.5 u right");
                    Assert.AreEqual(30, _health.Model.Current, "health 30");
                    Assert.IsTrue(beam.activeSelf);
                    Assert.IsTrue(_director.LocksControls, "still locked while kneeling");
                }
            }
            Assert.IsTrue(sawBeamHit, "the beam fell");
            Assert.AreEqual(1f, beam.transform.position.y, 1e-3f, "the beam lies on the floor");

            Frames(1.0);
            Assert.IsFalse(_director.Kneeling);
            Assert.IsFalse(_director.LocksControls, "controls back when the Disciple stands");
        }

        [Test]
        public void ConfigAsset_CarriesTheSpecValues()
        {
            PrologueSettings s = Load<PrologueConfig>("Config/PrologueConfig.asset").Settings;
            PrologueSettings d = PrologueSettings.Default;

            Assert.AreEqual(d.leadTimeSeconds, s.leadTimeSeconds);
            Assert.AreEqual(d.beamHealth, s.beamHealth);
            Assert.AreEqual(d.teaCharges, s.teaCharges);
            Assert.AreEqual(d.elderFollowDistance, s.elderFollowDistance);
            Assert.AreEqual(d.elderTeleportDistance, s.elderTeleportDistance);
            Assert.AreEqual(d.elderPushBack, s.elderPushBack);
            Assert.AreEqual(d.cameraBlendSeconds, s.cameraBlendSeconds);
            Assert.AreEqual(d.entrySpeed, s.entrySpeed);
            Assert.AreEqual(d.entryStopMargin, s.entryStopMargin);
            Assert.AreEqual(d.discipleWalkSpeed, s.discipleWalkSpeed);
            Assert.AreEqual(d.wallNagIntervalSeconds, s.wallNagIntervalSeconds);
            Assert.AreEqual(d.elderLeadSpeed, s.elderLeadSpeed);
            Assert.AreEqual(d.crackAfterTypedSeconds, s.crackAfterTypedSeconds);
            Assert.AreEqual(d.elderTurnSeconds, s.elderTurnSeconds);
            Assert.AreEqual(d.dustAfterCrackSeconds, s.dustAfterCrackSeconds);
            Assert.AreEqual(d.pushStartSeconds, s.pushStartSeconds);
            Assert.AreEqual(d.pushEndSeconds, s.pushEndSeconds);
            Assert.AreEqual(d.elderPushDistance, s.elderPushDistance);
            Assert.AreEqual(d.beamHitSeconds, s.beamHitSeconds);
            Assert.AreEqual(d.beamFallSeconds, s.beamFallSeconds);
            Assert.AreEqual(d.kneelSeconds, s.kneelSeconds);
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(DATA + path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private static void Assign(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            Assert.IsNotNull(p, field);
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Call(object target, string method)
        {
            for (System.Type t = target.GetType(); t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                                                   | BindingFlags.DeclaredOnly);
                if (m == null) continue;
                m.Invoke(target, null);
                return;
            }
        }
    }
}
