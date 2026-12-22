using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Sightless.CameraRig;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Player;
using Sightless.Tests.Combat;
using Sightless.World;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// DEV-08 spec A, B, D, E with the real components on a fake clock (Unity callbacks run by reflection): an enemy hit
    /// takes its damage; death with Tea left respawns in place, without Tea at the door with the room reset; controls come
    /// back after 1.0 s; 3.0 s of invulnerability; a pit sends the player to the SafeGround touched last after 0.5 s with
    /// 1.0 s of invulnerability; a hazard that kills follows the death rule; Tea is ignored during a Strike.
    /// </summary>
    public class PlayerHealthComponentTests
    {
        private const double T = 100.0;
        private const double EPS = 1e-4;
        private const string DATA = "Assets/_Project/Data/";
        private static readonly Vector2 DOOR = new Vector2(-10f, 0f);
        private static readonly Vector2 SAFE_A = new Vector2(4f, 0f);
        private static readonly Vector2 SAFE_B = new Vector2(9f, 0f);
        private static readonly AttackSpec SABER = new AttackSpec("Saber", CombatResponse.Parry, 20);

        private readonly List<Object> _objects = new List<Object>();
        private FakeClock _clock;
        private CombatDirector _director;
        private PlayerHealth _health;
        private GameObject _player;
        private RoomTracker _tracker;
        private Room _room;
        private SaberBandit _saber;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock(T);
            _player = Make("Player", 0f);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", _player.transform);
            _director.Initialize(_clock);

            _saber = Make("Saber Bandit", -1.8f).AddComponent<SaberBandit>();
            Assign(_saber, "attack", Load<AttackDefinition>("Attacks/Attack_Saber.asset"));
            Assign(_saber, "rhythm", Load<EnemyRhythm>("Attacks/Rhythm_SaberBandit.asset"));
            Assign(_saber, "profile", Load<EnemyCombatProfile>("Enemies/Enemy_SaberBandit.asset"));
            Assign(_saber, "combat", _director);
            Call(_saber, "Awake");
            Call(_saber, "OnEnable");
            Call(_saber, "Start");

            GameObject roomGo = Make("Room", 0f, 2f);
            Set(roomGo.AddComponent<CameraRoom>(), "size", new Vector2(30f, 12f));
            _room = roomGo.AddComponent<Room>();
            GameObject door = Make("Door", DOOR.x, DOOR.y);
            door.transform.SetParent(roomGo.transform, true);
            Assign(_room, "entry", door.transform);
            var so = new SerializedObject(_room);
            so.FindProperty("enemies").arraySize = 1;
            so.FindProperty("enemies").GetArrayElementAtIndex(0).objectReferenceValue = _saber;
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (Vector2 p in new[] { SAFE_A, SAFE_B })
            {
                GameObject s = Make("SafeGround", p.x, p.y);
                s.transform.SetParent(roomGo.transform, true);
                s.AddComponent<SafeGround>();
            }
            Call(_room, "Awake");
            Call(_room, "OnEnable");

            _tracker = Make("Tracker", 0f).AddComponent<RoomTracker>();
            _tracker.SetRooms(new[] { _room });
            _tracker.UpdateRoom(Vector2.zero);

            var config = ScriptableObject.CreateInstance<PlayerHealthConfig>();
            _objects.Add(config);
            _health = _player.AddComponent<PlayerHealth>();
            Assign(_health, "config", config);
            Assign(_health, "combat", _director);
            Assign(_health, "rooms", _tracker);
            Call(_health, "Awake");
            Call(_health, "OnEnable");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _objects) Object.DestroyImmediate(o);
            _objects.Clear();
        }

        private void At(double t)
        {
            _clock.Now = t;
            _health.Step(t);
        }

        [Test]
        public void PlaytestGodMode_AbsorbsResolvedHitsAndClearsWhenDisabled()
        {
            Area1PlaytestMenu menu = MakePlaytestMenu();
            Assert.IsFalse(menu.GodMode);
            int absorbed = 0;
            _director.PlayerHitAbsorbed += _ => absorbed++;
            menu.ToggleGodMode();

            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, T + 0.5);
            _clock.Now = T + 1.0;
            _director.Resolver.Tick();

            Assert.AreEqual(1, absorbed);
            Assert.AreEqual(_health.Model.Max, _health.Model.Current);
            Call(menu, "OnDisable");
            Assert.IsFalse(menu.GodMode);
            Assert.IsFalse(_director.IsPlayerInvulnerable);
        }

        [Test]
        public void PlaytestRefillAndDreamReset_UseNormalPlayerLifeFlow()
        {
            var loop = new FakeDreamLoop { Health = _health };
            _health.SetDreamLoop(loop);
            Area1PlaytestMenu menu = MakePlaytestMenu();
            _health.TakeDamage(SABER.Damage, T);
            _health.SetTeaCharges(0);
            menu.RefillHealthAndTea();
            Assert.AreEqual(_health.Model.Max, _health.Model.Current);
            Assert.AreEqual(_health.Model.MaxTeaCharges, _health.Model.TeaCharges);

            menu.ToggleGodMode();
            Assert.IsTrue(menu.TriggerDreamReset());
            Assert.IsFalse(menu.GodMode);
            Assert.IsTrue(_health.Life.IsDreamWaking);
            Assert.AreEqual(0, _health.Model.TeaCharges);
            Assert.IsFalse(menu.TriggerDreamReset());
            At(T + 1.6);
            Assert.AreEqual(1, loop.Resets);
            Assert.AreEqual(_health.Model.MaxTeaCharges, _health.Model.TeaCharges);
        }

        [Test]
        public void PlaytestTeleport_UsesEntranceAndDoesNotEnterEncounter()
        {
            Area1PlaytestMenu menu = MakePlaytestMenu();
            var encounter = Make("Boss door", 0f).AddComponent<GatekeeperEncounter>();
            var teleporter = Make("Teleporter", 0f).AddComponent<ShrineTeleporter>();
            double now = T;
            teleporter.SetClock(() => now);
            Assign(teleporter, "health", _health);
            Assign(teleporter, "rooms", _tracker);
            Assign(menu, "teleporter", teleporter);
            Assign(menu, "gatekeeperEntrance", _room);
            Assign(menu, "encounter", encounter);

            Assert.IsTrue(menu.TeleportToGatekeeper());
            Assert.IsFalse(menu.TeleportToGatekeeper());
            now += 0.31;
            teleporter.Step();
            Assert.AreEqual(_room.EntryPoint, (Vector2)_player.transform.position);
            Assert.AreSame(_room, _tracker.Current);
            Assert.AreEqual(EncounterStage.Idle, encounter.Timeline.Stage);
            now += 0.31;
            teleporter.Step();
            Assert.IsFalse(teleporter.IsTeleporting);
            encounter.Timeline.Enter(now);
            encounter.Step(now += 0.31);
            encounter.Step(now += 0.31);
            encounter.Step(now += 1.01);
            Assert.AreEqual(EncounterStage.Fighting, encounter.Timeline.Stage);
            Assert.IsFalse(menu.TeleportToGatekeeper());
        }

        private Area1PlaytestMenu MakePlaytestMenu()
        {
            var menu = Make("Debug Menu", 0f).AddComponent<Area1PlaytestMenu>();
            Assign(menu, "combat", _director);
            Assign(menu, "health", _health);
            Call(menu, "OnEnable");
            return menu;
        }

        [Test]
        public void EnemyHit_TakesTheAttacksDamage()
        {
            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, T + 0.5);
            _clock.Now = T + 1.0;
            _director.Resolver.Tick();

            Assert.AreEqual(80, _health.Model.Current);
        }

        [Test]
        public void DeathWithTea_RespawnsInPlace_FullHealth_OneChargeLess_EnemiesKeepHealth()
        {
            _player.transform.position = new Vector3(2f, 0f, 0f);
            _saber.Health.TakeDamage(15);

            _health.TakeDamage(100, T);
            Assert.IsTrue(_health.ControlsLocked, "dying");
            At(T + 0.99);
            Assert.IsTrue(_health.ControlsLocked);
            At(T + 1.0);

            Assert.IsFalse(_health.ControlsLocked, "controls back after 1.0 s");
            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(1, _health.Model.TeaCharges);
            Assert.AreEqual(2f, _player.transform.position.x, 1e-5f, "where it died");
            Assert.AreEqual(_saber.Health.Max - 15, _saber.Health.Current, "the enemy keeps its health");
        }

        [Test]
        public void DeathWithoutTea_BackAtTheDoor_RoomReset()
        {
            _player.transform.position = new Vector3(2f, 0f, 0f);
            _health.SetTeaCharges(0);
            _saber.Health.TakeDamage(15);

            _health.TakeDamage(100, T);
            At(T + 1.0);

            Assert.AreEqual(DOOR, (Vector2)_player.transform.position);
            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(0, _health.Model.TeaCharges, "nothing else lost");
            Assert.AreEqual(_saber.Health.Max, _saber.Health.Current, "the room is reset");
        }

        [Test]
        public void Respawn_IsInvulnerableForThreeSeconds()
        {
            _health.TakeDamage(100, T);
            At(T + 1.0);

            _clock.Now = T + 1.0 + 2.99;
            Assert.IsTrue(_health.IsInvulnerable);
            Assert.IsTrue(_director.IsPlayerInvulnerable, "the director knows");
            _clock.Now = T + 1.0 + 3.01;
            Assert.IsFalse(_health.IsInvulnerable);
        }

        [Test]
        public void HitWhileRespawnInvulnerable_TakesNothing()
        {
            _health.TakeDamage(100, T);
            At(T + 1.0);

            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, T + 1.5);
            _clock.Now = T + 2.0;
            _director.Resolver.Tick();

            Assert.AreEqual(100, _health.Model.Current);
        }

        [Test]
        public void Death_HoldsEnemyCombos_UntilRespawnPlusOneAndAHalf()
        {
            _health.TakeDamage(100, T);

            Assert.AreEqual(T + 2.5, _director.CombosHeldUntil, EPS);
        }

        [Test]
        public void Pit_TakesTwenty_ThenSafeGroundTouchedLast_AfterHalfASecond_OneSecondInvulnerable()
        {
            _tracker.NoteTouched(0);
            var fall = new Vector2(7f, -4f); // nearer to B, but A was touched last

            _health.TouchHazard(HazardKind.Pit, fall, T);
            Assert.AreEqual(80, _health.Model.Current);
            Assert.IsTrue(_health.ControlsLocked);
            At(T + 0.49);
            Assert.AreNotEqual(SAFE_A, (Vector2)_player.transform.position);
            At(T + 0.5);

            Assert.AreEqual(SAFE_A, (Vector2)_player.transform.position);
            Assert.IsFalse(_health.ControlsLocked);
            _clock.Now = T + 1.49;
            Assert.IsTrue(_health.IsInvulnerable);
            _clock.Now = T + 1.51;
            Assert.IsFalse(_health.IsInvulnerable);
        }

        [Test]
        public void Pit_NoneTouched_NearestSafeGround()
        {
            _health.TouchHazard(HazardKind.Pit, new Vector2(8f, -4f), T);
            At(T + 0.5);

            Assert.AreEqual(SAFE_B, (Vector2)_player.transform.position);
        }

        [Test]
        public void SpikesWhileInvulnerable_DoNothing()
        {
            _health.TakeDamage(100, T);
            At(T + 1.0); // respawned, invulnerable until T + 4.0

            _health.TouchHazard(HazardKind.Spikes, new Vector2(5f, 0f), T + 1.1);

            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(LifeState.Alive, _health.Life.State, "no return to SafeGround");
        }

        [Test]
        public void PitWhileInvulnerable_NoDamage_StillBackAtSafeGroundAfterHalfASecond()
        {
            _tracker.NoteTouched(0);
            _health.TakeDamage(100, T);
            At(T + 1.0); // respawned, invulnerable

            _health.TouchHazard(HazardKind.Pit, new Vector2(7f, -4f), T + 1.0);
            Assert.AreEqual(100, _health.Model.Current, "no damage");
            Assert.IsTrue(_health.ControlsLocked);
            At(T + 1.49);
            Assert.AreNotEqual(SAFE_A, (Vector2)_player.transform.position);
            At(T + 1.5);

            Assert.AreEqual(SAFE_A, (Vector2)_player.transform.position);
            Assert.IsFalse(_health.ControlsLocked);
            Assert.AreEqual(100, _health.Model.Current);
        }

        [Test]
        public void PitWhileInvulnerable_KeepsTheLongerInvulnerability()
        {
            _health.TakeDamage(100, T);
            At(T + 1.0); // invulnerable until T + 4.0
            At(T + 1.5); // 2.5 s left

            _health.TouchHazard(HazardKind.Pit, new Vector2(7f, -4f), T + 1.5);
            At(T + 2.0); // back at SafeGround: max(2.0 s left, 1.0 s) = 2.0 s

            Assert.AreEqual(2.0, _health.Life.InvulnerableRemaining(T + 2.0), EPS);
            _clock.Now = T + 3.99;
            Assert.IsTrue(_health.IsInvulnerable);
            _clock.Now = T + 4.01;
            Assert.IsFalse(_health.IsInvulnerable);
        }

        [Test]
        public void PitWhileInvulnerable_TeaKeepsHealing()
        {
            _health.TakeDamage(100, T);
            At(T + 1.0); // respawned, invulnerable
            _health.TakeDamage(60, T + 1.0); // 40
            Assert.IsTrue(_health.PressTea(T + 1.0).Drank()); // last charge; +60 over T + 1.0 … T + 2.0
            At(T + 1.4);
            int beforeFall = _health.Model.Current;

            _health.TouchHazard(HazardKind.Pit, new Vector2(7f, -4f), T + 1.4);
            At(T + 1.7); // still returning

            Assert.Greater(_health.Model.Current, beforeFall, "heals while returning");
            At(T + 2.0);
            Assert.AreEqual(100, _health.Model.Current);
        }

        [Test]
        public void HazardThatKills_FollowsTheDeathRule_RespawnAtSafeGround()
        {
            _tracker.NoteTouched(1);
            _health.TakeDamage(80, T);

            _health.TouchHazard(HazardKind.Pit, new Vector2(3f, -4f), T + 0.1);
            Assert.AreEqual(LifeState.Dying, _health.Life.State);
            At(T + 1.1);

            Assert.AreEqual(SAFE_B, (Vector2)_player.transform.position);
            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(1, _health.Model.TeaCharges);
        }

        [Test]
        public void SpikesThatKill_WithTeaLeft_WithADreamLoop_RespawnAtSafeGround_NotTheAshShrine()
        {
            var loop = new FakeDreamLoop();
            _health.SetDreamLoop(loop);
            _tracker.NoteTouched(1);
            _health.TakeDamage(80, T);

            _health.TouchHazard(HazardKind.Spikes, new Vector2(3f, 0f), T + 0.1);
            At(T + 1.1);

            Assert.AreEqual(SAFE_B, (Vector2)_player.transform.position);
            Assert.AreEqual(1, _health.Model.TeaCharges);
            Assert.AreEqual(0, loop.Resets);
        }

        [Test]
        public void HazardHurt_IsRaisedForSpikesAndPits_AlsoWhenItKills()
        {
            var kinds = new List<HazardKind>();
            _health.HazardHurt += k => kinds.Add(k);

            _health.TouchHazard(HazardKind.Spikes, new Vector2(3f, 0f), T);
            At(T + 2.0); // back and past the 1 s invulnerability
            _health.TakeDamage(70, T + 2.0);
            _health.TouchHazard(HazardKind.Pit, new Vector2(3f, -4f), T + 2.1);

            CollectionAssert.AreEqual(new[] { HazardKind.Spikes, HazardKind.Pit }, kinds);
            Assert.AreEqual(LifeState.Dying, _health.Life.State, "the pit killed");
        }

        [Test]
        public void HazardHurt_WhileInvulnerable_SpikesSayNothing_APitStillSounds()
        {
            var kinds = new List<HazardKind>();
            _health.TakeDamage(100, T);
            At(T + 1.0); // respawned: 3 s invulnerable
            _health.HazardHurt += k => kinds.Add(k);

            _health.TouchHazard(HazardKind.Spikes, new Vector2(3f, 0f), T + 1.5);
            _health.TouchHazard(HazardKind.Pit, new Vector2(3f, -4f), T + 1.6);

            CollectionAssert.AreEqual(new[] { HazardKind.Pit }, kinds);
        }

        [Test]
        public void Tea_LocksControlsForPointFourSeconds_HealsOverOneSecond()
        {
            _health.TakeDamage(60, T);

            Assert.AreEqual(DrinkOutcome.Drank, _health.PressTea(T));
            Assert.IsTrue(_health.ControlsLocked);
            At(T + 0.5);
            Assert.IsFalse(_health.ControlsLocked, "controls back after 0.4 s while health still rises");
            Assert.AreEqual(70, _health.Model.Current);
            At(T + 1.0);
            Assert.AreEqual(100, _health.Model.Current);
        }

        [Test]
        public void Tea_WhileDying_IsDenied()
        {
            _health.TakeDamage(100, T);

            Assert.AreEqual(DrinkOutcome.DeniedBusy, _health.PressTea(T + 0.5));
            Assert.AreEqual(2, _health.Model.TeaCharges);
        }

        [Test]
        public void Tea_DuringAStrike_IsDenied()
        {
            var strike = _player.AddComponent<PlayerStrike>();
            Assign(strike, "combat", _director);
            Assign(strike, "config", Load<StrikeConfig>("Config/StrikeConfig.asset"));
            Call(strike, "Awake");
            Assign(_health, "strike", strike);
            _health.TakeDamage(30, T);
            strike.Model.Press(T, grounded: true, counterAvailable: false);

            Assert.AreEqual(DrinkOutcome.DeniedBusy, _health.PressTea(T + 0.01));
            Assert.AreEqual(2, _health.Model.TeaCharges);
        }

        [Test]
        public void CombatPresses_WhileControlsLocked_AreNotJudged()
        {
            var glue = _player.AddComponent<PlayerCombatInput>();
            Assign(glue, "combat", _director);
            Assign(glue, "health", _health);
            int judged = 0;
            _director.Judged += r => judged++;
            MethodInfo parry = typeof(PlayerCombatInput).GetMethod("OnParry", BindingFlags.Instance | BindingFlags.NonPublic);

            _health.TakeDamage(30, T);
            _health.PressTea(T); // 0.4 s of drinking
            parry.Invoke(glue, new object[] { T + 0.1 });
            Assert.AreEqual(0, judged, "dropped while drinking");

            _clock.Now = T + 0.5;
            parry.Invoke(glue, new object[] { T + 0.5 });
            Assert.AreEqual(1, judged, "judged (a Whiff) once the lock is over");
        }

        // ---------- harness ----------

        // ---------- DEV-06: locks from outside (a dialogue with lock = yes) ----------

        [Test]
        public void ExternalLock_LocksControlsWhileItHolds()
        {
            bool dialogue = true;
            System.Func<bool> lockSource = () => dialogue;
            _health.AddControlLock(lockSource);

            Assert.IsTrue(_health.ControlsLocked);
            Assert.IsTrue(_health.IsLockedExternally);
            dialogue = false;
            Assert.IsFalse(_health.ControlsLocked, "released with the dialogue");
            dialogue = true;
            _health.RemoveControlLock(lockSource);
            Assert.IsFalse(_health.ControlsLocked, "removed");
        }

        [Test]
        public void ExternalLock_TeaDroppedSilently_NoChargeUsed()
        {
            _health.TakeDamage(50, T);
            var denied = new List<DrinkOutcome>();
            _health.DrinkDenied += denied.Add;
            _health.AddControlLock(() => true);

            Assert.AreEqual(DrinkOutcome.IgnoredLocked, _health.PressTea(T + 0.1));
            Assert.AreEqual(2, _health.Model.TeaCharges);
            Assert.AreEqual(50, _health.Model.Current);
            CollectionAssert.IsEmpty(denied, "no \"denied\" sound while a dialogue locks");
        }

        [Test]
        public void ExternalLock_Released_TeaWorksAgain()
        {
            _health.TakeDamage(50, T);
            bool dialogue = true;
            _health.AddControlLock(() => dialogue);
            _health.PressTea(T + 0.1);
            dialogue = false;

            Assert.AreEqual(DrinkOutcome.Drank, _health.PressTea(T + 0.2));
            Assert.AreEqual(1, _health.Model.TeaCharges);
        }

        [Test]
        public void ExternalLock_DoesNotTouchInvulnerability()
        {
            _health.AddControlLock(() => true);
            Assert.IsFalse(_health.IsInvulnerable);
            Assert.IsFalse(_director.IsPlayerInvulnerable);
        }

        // ---------- DEV-14: the dream wake ----------

        private sealed class FakeDreamLoop : IDreamLoop
        {
            public Vector2 Wake = new Vector2(-40f, 0f);
            public int Resets;
            public int TeaAtReset = -1;
            public PlayerHealth Health;

            public bool TryGetWakePoint(out Vector2 feet)
            {
                feet = Wake;
                return true;
            }

            public void WakeReset()
            {
                Resets++;
                if (Health != null) TeaAtReset = Health.Model.TeaCharges;
            }
        }

        [Test]
        public void NoTea_WithADreamLoop_ResetsOnTheBlackScreen_AndWakesAtTheAshShrine_Full()
        {
            var loop = new FakeDreamLoop { Health = _health };
            _health.SetDreamLoop(loop);
            _player.transform.position = new Vector3(5f, 0f, 0f);
            _health.SetTeaCharges(0);

            _health.TakeDamage(100, T);
            At(T + 1.59);
            Assert.AreEqual(0, loop.Resets, "not before the screen is black");
            At(T + 1.6);

            Assert.AreEqual(1, loop.Resets);
            Assert.AreEqual(new Vector2(-40f, 0f), (Vector2)_player.transform.position);
            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(2, _health.Model.TeaCharges, "full Tea");
            Assert.IsTrue(_health.ControlsLocked, "still locked while the screen lightens");
            At(T + 2.5);
            Assert.IsFalse(_health.ControlsLocked);
            Assert.AreEqual(1, loop.Resets, "reset once");
        }

        [Test]
        public void NoTea_WithADreamLoop_RefillsToTheRaisedMaximum()
        {
            _health.SetDreamLoop(new FakeDreamLoop());
            _health.Model.SetMaxTeaCharges(3);
            _health.SetTeaCharges(0);

            _health.TakeDamage(100, T);
            At(T + 1.6);

            Assert.AreEqual(3, _health.Model.TeaCharges);
        }

        [Test]
        public void TeaLeft_WithADreamLoop_RespawnsInPlace_WithoutAReset()
        {
            var loop = new FakeDreamLoop();
            _health.SetDreamLoop(loop);
            _player.transform.position = new Vector3(2f, 0f, 0f);

            _health.TakeDamage(100, T);
            At(T + 1.0);

            Assert.AreEqual(0, loop.Resets);
            Assert.AreEqual(1, _health.Model.TeaCharges);
            Assert.AreEqual(2f, _player.transform.position.x, 1e-5f);
        }

        [Test]
        public void DreamWake_HoldsEnemyCombos_UntilTheScreenIsLightPlusOneAndAHalf()
        {
            _health.SetDreamLoop(new FakeDreamLoop());
            _health.SetTeaCharges(0);

            _health.TakeDamage(100, T);

            Assert.AreEqual(T + 2.5 + 1.5, _director.CombosHeldUntil, EPS);
        }

        [Test]
        public void Override_WinsOverTheDreamLoop()
        {
            var loop = new FakeDreamLoop();
            _health.SetDreamLoop(loop);
            _health.SetRespawnOverride(new FixedPoint { Point = new Vector2(61f, 1f) });
            _health.SetTeaCharges(0);

            _health.TakeDamage(100, T);
            At(T + 1.0);

            Assert.AreEqual(RespawnKind.Checkpoint, _health.Life.PendingRespawn.Kind);
            Assert.AreEqual(0, loop.Resets);
        }

        // ---------- LD-01: checkpoint respawn (the Prologue), scripted health, camera shake ----------

        private sealed class FixedPoint : IRespawnOverride
        {
            public Vector2 Point;
            public bool Gives = true;

            public bool TryGetRespawnPoint(out Vector2 feet)
            {
                feet = Point;
                return Gives;
            }
        }

        [Test]
        public void Override_DeathRespawnsAtItsPoint_FullHealth_TeaRefilled_RoomNotReset()
        {
            _health.SetRespawnOverride(new FixedPoint { Point = new Vector2(61f, 1f) });
            _player.transform.position = new Vector3(70f, 1f, 0f);
            _health.SetTeaCharges(0);
            _saber.Health.TakeDamage(15);

            _health.TakeDamage(100, T);
            At(T + 1.0);

            Assert.AreEqual(new Vector2(61f, 1f), (Vector2)_player.transform.position);
            Assert.AreEqual(100, _health.Model.Current);
            Assert.AreEqual(2, _health.Model.TeaCharges, "Tea back to 2");
            Assert.AreEqual(_saber.Health.Max - 15, _saber.Health.Current, "the room is not reset: the level resets its own");
        }

        [Test]
        public void Override_WithTeaLeft_UsesNoCharge()
        {
            _health.SetRespawnOverride(new FixedPoint { Point = new Vector2(61f, 1f) });
            _health.SetTeaCharges(1);

            _health.TakeDamage(100, T);
            At(T + 1.0);

            Assert.AreEqual(2, _health.Model.TeaCharges);
            Assert.AreEqual(RespawnKind.Checkpoint, _health.Life.PendingRespawn.Kind);
        }

        [Test]
        public void Override_GivingNoPoint_FallsBackToTheNormalRule()
        {
            _health.SetRespawnOverride(new FixedPoint { Gives = false });
            _player.transform.position = new Vector3(2f, 0f, 0f);

            _health.TakeDamage(100, T);
            At(T + 1.0);

            Assert.AreEqual(1, _health.Model.TeaCharges, "in place, one charge used");
            Assert.AreEqual(2f, _player.transform.position.x, 1e-5f);
        }

        [Test]
        public void Override_KeepsTheDeathTime_Invulnerability_AndTheEnemyHold()
        {
            _health.SetRespawnOverride(new FixedPoint { Point = new Vector2(61f, 1f) });

            _health.TakeDamage(100, T);

            Assert.AreEqual(T + 2.5, _director.CombosHeldUntil, EPS);
            At(T + 1.0);
            _clock.Now = T + 3.99;
            Assert.IsTrue(_health.IsInvulnerable);
        }

        [Test]
        public void SetHealthScripted_WhileInvulnerable_StillSets30_AndNeverKills()
        {
            _health.TakeDamage(100, T);
            At(T + 1.0); // respawned, invulnerable for 3 s
            Assert.IsTrue(_health.IsInvulnerable);

            Assert.IsTrue(_health.SetHealthScripted(30));
            Assert.AreEqual(30, _health.Model.Current);
            Assert.AreEqual(LifeState.Alive, _health.Life.State);

            _health.SetHealthScripted(0);
            Assert.AreEqual(1, _health.Model.Current, "never kills");
            Assert.AreEqual(LifeState.Alive, _health.Life.State);
        }

        [Test]
        public void SetHealthScripted_From20_Gives30()
        {
            _health.TakeDamage(80, T);

            _health.SetHealthScripted(30);

            Assert.AreEqual(30, _health.Model.Current);
        }

        [Test]
        public void SetHealthScripted_WhileDying_IsIgnored()
        {
            _health.TakeDamage(100, T);

            Assert.IsFalse(_health.SetHealthScripted(30));
        }

        private GameCamera AddCamera()
        {
            var cam = Make("Camera", 0f).AddComponent<GameCamera>();
            Assign(cam, "config", Load<CameraConfig>("Config/CameraConfig.asset"));
            Assign(_health, "gameCamera", cam);
            return cam;
        }

        [Test]
        public void EnemyHitThatTakesHealth_ShakesHit()
        {
            GameCamera cam = AddCamera();
            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, T + 0.5);
            _clock.Now = T + 1.0;
            _director.Resolver.Tick();

            Assert.AreEqual(1, cam.ShakeCount);
            Assert.AreEqual(ShakeKind.Hit, cam.LastShake);
            Assert.IsTrue(cam.IsShaking);
        }

        [Test]
        public void HitWhileInvulnerable_DoesNotShake()
        {
            GameCamera cam = AddCamera();
            _health.TakeDamage(100, T);
            At(T + 1.0); // invulnerable

            _director.Resolver.RegisterAttack(SABER, CombatSide.Left, T + 1.5);
            _clock.Now = T + 2.0;
            _director.Resolver.Tick();

            Assert.AreEqual(0, cam.ShakeCount);
        }

        [Test]
        public void Counter_ShakesCounter_OrdinaryStrike_DoesNot()
        {
            GameCamera cam = AddCamera();

            _director.ReportStruck(_saber, new StrikeOutcome(10, false, VulnerabilityState.Opening));
            Assert.AreEqual(0, cam.ShakeCount);
            _director.ReportStruck(_saber, new StrikeOutcome(30, true, VulnerabilityState.Staggered));

            Assert.AreEqual(ShakeKind.Counter, cam.LastShake);
        }

        [Test]
        public void HazardAndDebugDamage_DoNotShake()
        {
            GameCamera cam = AddCamera();

            _health.TouchHazard(HazardKind.Spikes, new Vector2(5f, 0f), T);
            _health.TakeDamage(10, T + 2.0);

            Assert.AreEqual(0, cam.ShakeCount);
        }

        private GameObject Make(string name, float x, float y = 0f)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, y, 0f);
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

        private static void Set(Object target, string field, Vector2 value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).vector2Value = value;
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
