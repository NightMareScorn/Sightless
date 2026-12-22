using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using Sightless.Audio;
using Sightless.World;
using Sightless.Combat;
using Sightless.Enemies;
using Sightless.Tests.Combat;
using Sightless.UI;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Boss
{
    /// <summary>
    /// DEV-15: the real Gatekeeper (its assets, the resolver, the director) on a fake clock: the Heavy needs a Dodge, a
    /// Perfect Dodge staggers it for 1.0 s, a Parry on it is a Hit for 40; three guarded Strikes between combos make it
    /// backstep, none while a combo plays; a dream reset gives the fight back at full health.
    /// </summary>
    public class GatekeeperFightTests
    {
        private const double FRAME = 1.0 / 60.0;
        private const string BOSS = "Assets/_Project/Data/Boss/";

        private readonly List<GameObject> _objects = new List<GameObject>();
        private FakeClock _clock;
        private CombatDirector _director;
        private Gatekeeper _boss;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects) Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void Encounter_PlaysRoarOncePerAttemptAndDeathOnce()
        {
            Build(0f, -1.5f, startFight: false);
            var scheduler = _director.gameObject.AddComponent<AudioCueScheduler>();
            scheduler.SetClock(_clock);
            Assign(_director, "scheduler", scheduler);
            var encounter = Make("Encounter", 0f).AddComponent<GatekeeperEncounter>();
            Assign(encounter, "boss", _boss);
            Assign(encounter, "combat", _director);
            AudioClip roar = Load<AudioClip>("Assets/_Project/Audio/SFX/sfx_b1_roar.wav");
            AudioClip death = Load<AudioClip>("Assets/_Project/Audio/SFX/sfx_b1_death.wav");
            Assign(encounter, "roarClip", roar);
            Assign(encounter, "deathClip", death);
            Call(encounter, "OnEnable");

            var timeline = encounter.Timeline;
            double start = _clock.Now;
            timeline.Enter(start);
            double cut = start + timeline.FadeOut;
            double settling = cut + timeline.FadeIn;
            encounter.Step(cut);
            Assert.AreEqual(0, CueCount(roar));
            encounter.Step(settling);
            Assert.AreEqual(1, CueCount(roar));
            encounter.Step(settling + timeline.StartDelay - FRAME);
            Assert.IsFalse(_boss.FightStarted);
            encounter.Step(settling + timeline.StartDelay);
            Assert.IsTrue(_boss.FightStarted);
            _boss.Health.TakeDamage(_boss.Health.Max / 2 + 1);
            encounter.Step(settling + timeline.StartDelay + FRAME);
            Assert.AreEqual(1, CueCount(roar));
            Assert.AreEqual(0, CueCount(death));

            encounter.OnDreamReset();
            start += 10;
            timeline.Enter(start);
            encounter.Step(start + timeline.FadeOut);
            encounter.Step(start + timeline.FadeOut + timeline.FadeIn);
            Assert.AreEqual(2, CueCount(roar));

            MethodInfo directDamage = typeof(RhythmEnemy).GetMethod("TakeDirectDamage", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(directDamage.Invoke(_boss, new object[] { _boss.Health.Max }), Is.True);
            Assert.That(directDamage.Invoke(_boss, new object[] { 1 }), Is.False);
            Assert.AreEqual(EncounterStage.BossDown, timeline.Stage);
            Assert.AreEqual(1, CueCount(death));

            int CueCount(AudioClip clip) =>
                scheduler.GetComponentsInChildren<AudioSource>().Count(source => source.clip == clip);
        }

        [Test]
        public void Heavy_UsesFinalTell2AtOriginalOffset()
        {
            AttackDefinition heavy = Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Heavy.asset");
            AudioClip clip = Load<AudioClip>("Assets/_Project/Audio/SFX/sfx_b1_heavy.wav");
            CollectionAssert.AreEqual(new[] { clip }, heavy.Tell2Clips);
            Assert.AreEqual(0.25f, heavy.Tell2OffsetSeconds);
            Assert.AreEqual(1f, heavy.BasePitch);
            Assert.AreEqual(0f, heavy.PitchVariation);
        }

        [Test]
        public void PlaytestBossHealth_LeavesFinishingStrikeAndDeathEventInNormalFlow()
        {
            double rest = BuildAtRest(1.2);
            int deaths = 0;
            _boss.Died += _ => deaths++;

            Assert.IsFalse(_boss.SetHealthForPlaytest(0));
            Assert.IsTrue(_boss.SetHealthForPlaytest(120));
            Assert.AreEqual(120, _boss.Health.Current);
            Assert.IsTrue(_boss.SetHealthForPlaytest(1));
            Assert.IsTrue(_boss.SetHealthForPlaytest(120));
            Assert.AreEqual(120, _boss.Health.Current);
            Assert.IsTrue(_boss.SetHealthForPlaytest(1));
            Assert.AreEqual(1, _boss.Health.Current);
            Assert.AreEqual(0, deaths);

            Assert.IsTrue(_boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, rest + 0.3, out StrikeOutcome finishing));
            Assert.IsTrue(finishing.Killed);
            Assert.AreEqual(1, deaths);
            Assert.IsFalse(_boss.SetHealthForPlaytest(120));
        }

        [Test]
        public void Heavy_IsADodgeAttack_Of40()
        {
            Build(0f, -1.5f);

            AttackDefinition heavy = _boss.AttackOf(HeavyOf());

            Assert.AreEqual(CombatResponse.Dodge, heavy.CorrectResponse);
            Assert.AreEqual(40, heavy.Damage);
            Assert.AreEqual(GatekeeperHit.Heavy, _boss.KindOf(HeavyOf()));
        }

        [Test]
        public void Heavy_PerfectDodge_Staggers1Second()
        {
            Build(0f, -1.5f);
            IncomingAttack heavy = HeavyOf();

            RunUntil(heavy.ActiveTime - FRAME);
            _clock.Now = heavy.ActiveTime;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Dodge, CombatSide.Left, heavy.ActiveTime);
            RunUntil(heavy.ActiveTime + 0.3);

            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.IsTrue(_boss.IsStaggered);
            Assert.AreEqual(1.0, _boss.Vulnerability.StaggerEnd - _boss.Vulnerability.StaggerStart, 1e-6);
            Assert.AreEqual(_boss.Vulnerability.StaggerStart, _boss.HeavyDodgedAt, "the animation shows the chop first");
        }

        [Test]
        public void DartsOpener_PerfectParry_FliesBack_15Damage_FlinchOnArrival_ComboGoesOn()
        {
            StartPattern(4, -5f); // Darts, Slash, Slash
            IncomingAttack darts = _boss.LiveAttackAt(0);

            PerfectParry(darts);

            Assert.AreEqual(GatekeeperHit.Darts, _boss.KindOf(darts), "still known after it was judged");
            Assert.IsTrue(_boss.Reflections.IsActive);
            Assert.IsFalse(_boss.IsStaggered, "not before the darts arrive");
            RunUntil(darts.ActiveTime + 0.2);
            Assert.AreEqual(300, _boss.Health.Current);
            RunUntil(darts.ActiveTime + 0.35); // 0.1 s + 5 u at 30 u/s
            Assert.AreEqual(285, _boss.Health.Current);
            Assert.IsTrue(_boss.IsStaggered);
            Assert.AreEqual(0.5, _boss.Vulnerability.StaggerEnd - _boss.Vulnerability.StaggerStart, 1e-6);
            Assert.AreEqual(2, _boss.LiveAttackCount, "the two Slashes still come");
        }

        [Test]
        public void DartsOpener_EarlyPerfect_FlinchDuringTheLunge_StillClosesInBeforeTheSlash()
        {
            StartPattern(4, -5f);
            IncomingAttack darts = _boss.LiveAttackAt(0);
            IncomingAttack slash = _boss.LiveAttackAt(1);

            PerfectParry(darts, early: 0.15); // the darts arrive about 0.12 s into the 0.3 s lunge
            RunUntil(darts.ActiveTime + 0.2);
            Assert.IsTrue(_boss.IsStaggered);
            Assert.Greater(_boss.transform.position.x + 5f, 2.5f, "stopped on the way");
            RunUntil(slash.ActiveTime);

            Assert.AreEqual(1.5f, _boss.transform.position.x + 5f, 0.05f, "1.5 u from the player when the Slash lands");
        }

        [Test]
        public void DartsLast_PerfectParry_FliesBack_ThenStaggers1Second()
        {
            StartPattern(5, -1.5f); // Slash, Slash, Darts
            IncomingAttack darts = _boss.LiveAttackAt(2);

            PerfectParry(darts);
            RunUntil(darts.ActiveTime + 0.35);

            Assert.AreEqual(285, _boss.Health.Current);
            Assert.IsTrue(_boss.IsStaggered);
            Assert.AreEqual(1.0, _boss.Vulnerability.StaggerEnd - _boss.Vulnerability.StaggerStart, 1e-6);
        }

        [Test]
        public void SlashPerfectParry_SendsNothingBack()
        {
            Build(0f, -1.5f);
            PerfectParry(_boss.LiveAttackAt(0));

            Assert.IsFalse(_boss.Reflections.IsActive);
            Assert.IsTrue(_boss.IsStaggered, "a blade makes it flinch at once");
        }

        [Test]
        public void SlashPerfectParry_IsNotAHeavyDodge()
        {
            Build(0f, -1.5f);
            IncomingAttack slash = _boss.LiveAttackAt(0);
            Assert.AreEqual(GatekeeperHit.Slash, _boss.KindOf(slash));

            RunUntil(slash.ActiveTime - FRAME);
            _clock.Now = slash.ActiveTime;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Right, slash.ActiveTime);

            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.IsTrue(_boss.IsStaggered);
            Assert.AreEqual(double.NegativeInfinity, _boss.HeavyDodgedAt);
        }

        [Test]
        public void HeavyTell2_IsScheduledAQuarterSecondBeforeTheBlow_AlsoAfterAFlinch()
        {
            Build(0f, -1.5f, startFight: false);
            var scheduler = _director.gameObject.AddComponent<AudioCueScheduler>();
            scheduler.SetClock(_clock);
            Assign(_director, "scheduler", scheduler);
            StartSlashHeavy();
            AudioClip clip = Load<AudioClip>("Assets/_Project/Audio/SFX/sfx_b1_heavy.wav");
            IncomingAttack slash = _boss.LiveAttackAt(0);
            IncomingAttack heavy = HeavyOf();

            RunUntil(slash.ActiveTime - FRAME);
            _clock.Now = slash.ActiveTime;
            _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Right, slash.ActiveTime);
            Assert.IsTrue(_boss.IsStaggered, "flinch");

            Assert.AreEqual(1, _boss.LiveAttackCount, "the Heavy still comes");
            Assert.AreEqual(1, scheduler.GetComponentsInChildren<AudioSource>().Count(s => s.clip == clip));

            // Its voice is taken until the clip (started at T - 0.25 s) and the 0.05 s margin are over: not cancelled, on time.
            double end = heavy.ActiveTime - 0.25 + clip.length + 0.05;
            RunUntil(end - 0.02);
            Assert.AreEqual(1, scheduler.BusyVoiceCount, "the cue is kept");
            RunUntil(end + 0.02);
            Assert.AreEqual(0, scheduler.BusyVoiceCount, "it started at T - 0.25 s");
        }

        [Test]
        public void HealthBar_StartedBeforeTheBoss_FollowsItsHealth()
        {
            var fill = new GameObject("Fill", typeof(RectTransform));
            _objects.Add(fill);
            var rect = (RectTransform)fill.transform;
            BossHealthBarView bar = null;
            Build(0f, -1.5f, startFight: false, beforeBossStart: () =>
            {
                bar = Make("Bar", 0f).AddComponent<BossHealthBarView>();
                Assign(bar, "boss", _boss);
                Assign(bar, "fill", rect);
                Assert.IsNull(_boss.Health, "the boss has no health yet");
                Call(bar, "Start");
            });

            bar.Show();
            Assert.AreEqual(300, bar.Model.Max);
            Assert.AreEqual(200f, rect.sizeDelta.x);
            _boss.Health.TakeDamage(150);
            Call(bar, "LateUpdate");
            Assert.AreEqual(100f, rect.sizeDelta.x);
            bar.ResetBar();
            _boss.Health.Reset();
            bar.Show();
            Assert.AreEqual(200f, rect.sizeDelta.x);
        }

        [Test]
        public void QueueHeavy_NextComboEndsWithAHeavy_Once()
        {
            Build(0f, -1.5f, startFight: false);
            Assert.IsFalse(_boss.QueueHeavyForPlaytest(), "not before the fight");
            _boss.BeginFight();

            Assert.IsTrue(_boss.QueueHeavyForPlaytest());
            Assert.IsTrue(_boss.HeavyQueued);
            for (int i = 0; i < 60 * 8 && _boss.LiveAttackCount == 0; i++) Frame();

            Assert.AreEqual((int)GatekeeperHit.Heavy, _boss.CurrentCombo.Attacks.Last().Kind);
            Assert.IsFalse(_boss.HeavyQueued);
        }

        [Test]
        public void QueueHeavy_SurvivesABackstepEvade_WithADartsOpener()
        {
            double start = BuildAtRest(1.2);
            RunUntil(start + 0.65);
            Assert.IsTrue(_boss.QueueHeavyForPlaytest());
            for (int i = 0; i < 3; i++)
            {
                _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome _);
                if (i < 2) RunUntil(_clock.Now + 0.1);
            }
            RunUntil(_clock.Now + 1.15);

            Assert.AreEqual(Gatekeeper.FightPhase.Combo, _boss.Phase);
            Assert.AreEqual((int)GatekeeperHit.Darts, _boss.CurrentCombo.Attacks[0].Kind);
            Assert.AreEqual((int)GatekeeperHit.Heavy, _boss.CurrentCombo.Attacks.Last().Kind);
        }

        [Test]
        public void Heavy_ParryIsAHit()
        {
            Build(0f, -1.5f);
            IncomingAttack heavy = HeavyOf();

            RunUntil(heavy.ActiveTime - FRAME);
            _clock.Now = heavy.ActiveTime;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Left, heavy.ActiveTime);

            Assert.AreEqual(CombatResult.Hit, r.Result);
            Assert.AreEqual(40, _boss.AttackOf(heavy).Damage);
        }

        [Test]
        public void ThreeGuardedStrikes_WithinASecond_BetweenCombos_MakeItBackstep3Units()
        {
            Build(0f, -8f, startFight: false);
            _boss.BeginFight(); // far from the player: it is walking to its opener, between combos
            RunUntil(_clock.Now + 0.1);
            float x0 = _boss.transform.position.x;

            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(_boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome o));
                Assert.IsTrue(o.Guarded, "a Strike outside Stagger and Opening is guarded");
                Assert.AreEqual(0, o.Damage);
                RunUntil(_clock.Now + 0.2);
            }
            RunUntil(_clock.Now + 0.4);

            Assert.AreEqual(300, _boss.Health.Current, "no damage");
            Assert.AreEqual(x0 + 3f, _boss.transform.position.x, 0.5f, "3 units away from the player");
            Assert.AreEqual(Gatekeeper.FightPhase.Combo, _boss.Phase, "Tell 1 of the next combo at once");
        }

        [Test]
        public void Gap_FirstPart_IsAnOpening_StrikeDealsNormalDamage()
        {
            double start = BuildAtRest(1.2);

            Assert.IsTrue(_boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, start + 0.3, out StrikeOutcome o));

            Assert.IsFalse(o.Guarded);
            Assert.AreEqual(10, o.Damage);
            Assert.AreEqual(VulnerabilityState.Opening, o.State);
        }

        [Test]
        public void Gap_AfterTheOpening_Guards()
        {
            double start = BuildAtRest(1.2);

            _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, start + 0.7, out StrikeOutcome o);

            Assert.IsTrue(o.Guarded);
            Assert.AreEqual(0, o.Damage);
        }

        [Test]
        public void Gap_UnderHalfHealth_0_6Opening_Then_0_2Guard()
        {
            double start = BuildAtRest(0.8, 200);

            Assert.AreEqual(start + 0.8, _boss.RestUntil, 1e-6);
            _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, start + 0.5, out StrikeOutcome inside);
            _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, start + 0.7, out StrikeOutcome after);

            Assert.AreEqual(10, inside.Damage);
            Assert.IsTrue(after.Guarded);
        }

        [Test]
        public void Backstep_CountsGuardedStrikesOnly_NotTheOnesInTheOpening()
        {
            double start = BuildAtRest(1.2);
            float x0 = _boss.transform.position.x;

            // two Strikes in the Opening (damage), then one guarded: only one counts, no backstep
            RunUntil(start + 0.3);
            _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome a);
            RunUntil(_clock.Now + 0.1);
            _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome b);
            RunUntil(start + 0.65);
            _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome c);
            RunUntil(_clock.Now + 0.1);

            Assert.IsFalse(a.Guarded);
            Assert.IsFalse(b.Guarded);
            Assert.IsTrue(c.Guarded);
            Assert.IsNull(_boss.ActiveStep, "one guarded Strike is not three");
            Assert.AreEqual(x0, _boss.transform.position.x, 0.01f);
        }

        [Test]
        public void Backstep_ThreeGuardedAfterTheOpening_ThenTheNextComboOpensWithDarts()
        {
            double start = BuildAtRest(1.2);
            float x0 = _boss.transform.position.x;

            RunUntil(start + 0.65);
            for (int i = 0; i < 3; i++)
            {
                _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome o);
                Assert.IsTrue(o.Guarded);
                if (i < 2) RunUntil(_clock.Now + 0.1);
            }
            RunUntil(_clock.Now + 0.15);
            Assert.IsTrue(_boss.NextPattern.OpensWithDarts, "redrawn from the Darts openers");
            Assert.AreEqual(GatekeeperStepKind.Backstep, _boss.ActiveStep?.Kind);
            RunUntil(_clock.Now + 1.0);

            Assert.AreEqual(x0 + 3f, _boss.transform.position.x, 0.5f);
            Assert.AreEqual(Gatekeeper.FightPhase.Combo, _boss.Phase);
            Assert.AreEqual((int)GatekeeperHit.Darts, _boss.CurrentCombo.Attacks[0].Kind);
        }

        [Test]
        public void GuardedStrikes_WhileACombo_PlaysDoNotMakeItBackstep()
        {
            Build(0f, -1.5f);
            Assert.AreEqual(Gatekeeper.FightPhase.Combo, _boss.Phase);
            float x0 = _boss.transform.position.x;

            for (int i = 0; i < 3; i++)
            {
                _boss.TryReceiveStrike(StrikeKind.Combo, 10, 10, _clock.Now, out StrikeOutcome _);
                RunUntil(_clock.Now + 0.1);
            }

            Assert.IsNull(_boss.ActiveStep);
            Assert.AreEqual(x0, _boss.transform.position.x, 0.01f);
        }

        [Test]
        public void ResetFight_GivesFullHealth_NotStarted_PatternsStartedOver()
        {
            Build(0f, -1.5f);
            _boss.Health.TakeDamage(120);
            GatekeeperPattern first;
            {
                var p = new GatekeeperPatternPicker(HitCountPicker.StableSeed(_boss.name));
                first = p.Pattern(p.Next());
            }

            _boss.ResetFight(new Vector3(0f, 0f, 0f));

            Assert.AreEqual(300, _boss.Health.Current);
            Assert.AreEqual(Gatekeeper.FightPhase.Waiting, _boss.Phase);
            Assert.IsFalse(_boss.FightStarted);
            Assert.AreEqual(first.Hits, _boss.NextPattern.Hits);
            Assert.AreEqual(0, _boss.LiveAttackCount);
        }

        // ---------- harness ----------

        /// <summary>Plays the Slash + Heavy combo to its end (the player never answers, with <paramref name="damage"/> taken
        /// first) and returns the start of the gap, with the arena wide enough for the boss to stay where it is.</summary>
        private double BuildAtRest(double expectedRest, int damage = 0)
        {
            Build(0f, -1.5f);
            _boss.SetArena(-30f, 30f);
            if (damage > 0) _boss.Health.TakeDamage(damage);
            for (int i = 0; i < 60 * 10 && _boss.Phase != Gatekeeper.FightPhase.Resting; i++) Frame();
            Assert.AreEqual(Gatekeeper.FightPhase.Resting, _boss.Phase);
            double start = _boss.RestUntil - expectedRest;
            Assert.AreEqual(_boss.CurrentCombo.LastActiveTime, start, 1e-6, "the gap starts at the last hit");
            return start;
        }

        /// <summary>The boss at 0, the player at <paramref name="playerX"/>, pattern <paramref name="index"/> live.</summary>
        private void StartPattern(int index, float playerX)
        {
            Build(0f, playerX, startFight: false);
            _boss.SetArena(-30f, 30f);
            _boss.ForceNextPattern(index);
            _boss.BeginFight();
            for (int i = 0; i < 60 * 8 && _boss.LiveAttackCount == 0; i++) Frame();
            Assert.AreEqual(GatekeeperPatterns.All[index].Hits.Length, _boss.LiveAttackCount);
        }

        /// <summary>A Parry toward the boss (it stands on the right) <paramref name="early"/> seconds before T.</summary>
        private void PerfectParry(IncomingAttack a, double early = 0.0)
        {
            double press = a.ActiveTime - early;
            RunUntil(press - FRAME);
            _clock.Now = press;
            JudgementRecord r = _director.Resolver.Submit(CombatResponse.Parry, CombatSide.Right, press);
            Assert.AreEqual(CombatResult.Perfect, r.Result);
            Assert.AreSame(a, r.Attack);
        }

        private IncomingAttack HeavyOf()
        {
            for (int i = 0; i < _boss.LiveAttackCount; i++)
                if (_boss.KindOf(_boss.LiveAttackAt(i)) == GatekeeperHit.Heavy) return _boss.LiveAttackAt(i);
            Assert.Fail("no Heavy live");
            return null;
        }

        /// <summary>The boss at <paramref name="bossX"/>, the player at <paramref name="playerX"/>; with the fight started, the
        /// pattern 7 (Slash, Heavy) is forced and played until both hits are live.</summary>
        private void Build(float bossX, float playerX, bool startFight = true, System.Action beforeBossStart = null)
        {
            _clock = new FakeClock(100.0);
            GameObject player = Make("Player", playerX);
            _director = Make("Combat", 0f).AddComponent<CombatDirector>();
            Assign(_director, "judgementConfig", Load<CombatJudgementConfig>("Assets/_Project/Data/Attacks/CombatJudgementConfig.asset"));
            Assign(_director, "player", player.transform);
            _director.Initialize(_clock);
            _boss = Make("The Gatekeeper", bossX).AddComponent<Gatekeeper>();
            Assign(_boss, "attack", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Slash.asset"));
            Assign(_boss, "thrust", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Thrust.asset"));
            Assign(_boss, "dartsAttack", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Darts.asset"));
            Assign(_boss, "heavy", Load<AttackDefinition>(BOSS + "Attack_Gatekeeper_Heavy.asset"));
            Assign(_boss, "rhythm", Load<EnemyRhythm>(BOSS + "Rhythm_Gatekeeper.asset"));
            Assign(_boss, "profile", Load<EnemyCombatProfile>(BOSS + "Enemy_Gatekeeper.asset"));
            Assign(_boss, "combat", _director);
            SetFloat(_boss, "leadTimeOverrideSeconds", 1.1f);
            Call(_boss, "Awake");
            Call(_boss, "OnEnable");
            beforeBossStart?.Invoke();
            Call(_boss, "Start");
            if (startFight) StartSlashHeavy();
        }

        private void StartSlashHeavy()
        {
            _boss.ForceNextPattern(6);
            _boss.BeginFight();
            for (int i = 0; i < 60 * 8 && _boss.LiveAttackCount < 2; i++) Frame();
            Assert.AreEqual(2, _boss.LiveAttackCount, "Slash and Heavy are live");
        }

        private void RunUntil(double t)
        {
            while (_clock.Now + FRAME <= t) Frame();
        }

        private void Frame()
        {
            _clock.Now += FRAME;
            if (_boss.isActiveAndEnabled) Call(_boss, "Update");
            Call(_director, "Update");
        }

        private GameObject Make(string name, float x)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(x, 0f, 0f);
            _objects.Add(go);
            return go;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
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

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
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
