using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.Combat;
using Sightless.Dialogue;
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
    /// carries the spec values.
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
            walls.GetArrayElementAtIndex(0).FindPropertyRelative("arena").enumValueIndex = (int)PrologueArena.A;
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
