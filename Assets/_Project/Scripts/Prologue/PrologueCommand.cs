using System.Collections.Generic;
using Sightless.CameraRig;
using Sightless.Dialogue;

namespace Sightless.Prologue
{
    /// <summary>What a <see cref="PrologueCommand"/> asks the scene to do.</summary>
    public enum PrologueCommandKind
    {
        /// <summary>Play <see cref="PrologueCommand.Lines"/> in the box; report <see cref="PrologueCommand.Key"/> when it ends.</summary>
        PlaySequence,
        /// <summary>Show the CALL <see cref="PrologueCommand.Key"/>.</summary>
        PlayCall,
        /// <summary>Play <see cref="PrologueCommand.Sound"/>.</summary>
        Sound,
        /// <summary>Switch the walls of <see cref="PrologueCommand.Arena"/> on (<see cref="PrologueCommand.Flag"/>) or off.</summary>
        Walls,
        /// <summary>Hold the camera on the centre of <see cref="PrologueCommand.Arena"/>.</summary>
        CameraHold,
        /// <summary>Let the camera follow again.</summary>
        CameraRelease,
        /// <summary>The Elder follows the Disciple.</summary>
        ElderFollow,
        /// <summary>The Elder walks to x = <see cref="PrologueCommand.Value"/> and stays there.</summary>
        ElderHold,
        /// <summary>The Elder is put at x = <see cref="PrologueCommand.Value"/> at once (respawn, debug jump).</summary>
        ElderPlace,
        /// <summary>
        /// The Elder is pushed <see cref="PrologueCommand.Value"/> u at once toward <see cref="PrologueCommand.Value2"/>
        /// (sign; 0 = left) (placeholder: step + blink).
        /// </summary>
        ElderPushBack,
        /// <summary>The Elder falls (beat 8).</summary>
        ElderFall,
        /// <summary>Count hits for the hits2 hint of <see cref="PrologueCommand.Hint"/>.</summary>
        ArmHits,
        /// <summary>Hold every enemy's new combos (<see cref="PrologueCommand.Flag"/> true) or release them.</summary>
        ComboHold,
        /// <summary>Take <see cref="PrologueCommand.Enemy"/> out of the fight (<see cref="PrologueCommand.Flag"/>) or bring it in.</summary>
        EnemyHeld,
        /// <summary>Show (<see cref="PrologueCommand.Flag"/>) or hide <see cref="PrologueCommand.Enemy"/>.</summary>
        EnemyShow,
        /// <summary>
        /// <see cref="PrologueCommand.Enemy"/> back at its start, full health, alive; held when <see cref="PrologueCommand.Flag"/>.
        /// </summary>
        EnemyReset,
        /// <summary>Play <see cref="PrologueCommand.Enemy"/>'s Tell 1 once, without attacking, <see cref="PrologueCommand.Value"/> s from now.</summary>
        PreviewTell1,
        /// <summary>The weapon CALLs (<c>CombatCallouts</c>) on (<see cref="PrologueCommand.Flag"/>) or off.</summary>
        Callouts,
        /// <summary>Health set to <see cref="PrologueCommand.Value"/> at once (ignores invulnerability, never kills).</summary>
        SetHealth,
        /// <summary>Tea charges back to <see cref="PrologueCommand.Value"/>.</summary>
        RefillTea,
        /// <summary>Full health and full Tea (debug jump).</summary>
        RefillAll,
        /// <summary>Camera shake <see cref="PrologueCommand.Shake"/>.</summary>
        Shake,
        /// <summary>
        /// The beam block falls from the top of the frame onto the floor by the Disciple in <see cref="PrologueCommand.Value"/> s
        /// (placeholder visual; beat 7).
        /// </summary>
        ShowBeam,
        /// <summary>Lock every control (<see cref="PrologueCommand.Flag"/>) or unlock (beat 8's own lock).</summary>
        LockControls,
        /// <summary>The Sect Leader appears (placeholder block).</summary>
        SectLeader,
        /// <summary>The Sect Leader's cut (placeholder: a red block flashes).</summary>
        Slash,
        /// <summary>The Disciple falls (beat 8).</summary>
        DiscipleFall,
        /// <summary>The screen fades to black over <see cref="PrologueCommand.Value"/> s.</summary>
        FadeToBlack,
        /// <summary>The Disciple is put at <see cref="PrologueCommand.Value"/> (x; feet on the ground) at once (debug jump).</summary>
        MovePlayer,
        /// <summary>
        /// <see cref="Enemy"/> appears at x <see cref="Value"/> (held) and runs into arena A; the director reports
        /// <see cref="PrologueBeatModel.OnEntranceArrived"/> when it stands where it should.
        /// </summary>
        EnemyEnter,
        /// <summary>
        /// The Disciple walks by itself (motor frozen, controls locked by the model) to x <see cref="Value"/> at
        /// <see cref="Value2"/> u/s, then faces right when <see cref="Flag"/> (left otherwise); the director reports
        /// <see cref="PrologueBeatModel.OnDiscipleArrived"/>.
        /// </summary>
        DiscipleMove,
        /// <summary>
        /// Beat 7: the Elder walks ahead to x <see cref="Value"/> at <see cref="Value2"/> u/s, then turns back to the
        /// Disciple; the director reports <see cref="PrologueBeatModel.OnElderLeadArrived"/>.
        /// </summary>
        ElderLead,
        /// <summary>Ends the box sequence <see cref="Key"/> now if it plays (or drops it from the queue): P7-01 cut short.</summary>
        StopSequence,
        /// <summary>Dust and embers fall from above the Elder (placeholder; beat 7).</summary>
        Dust,
        /// <summary>The Disciple kneels for <see cref="Value"/> s (placeholder: the body shrinks; beat 7).</summary>
        Kneel,
        /// <summary>
        /// Debug jump: stop the dialogue, walls off, camera released, combo hold off, controls unlocked, callouts on,
        /// the Sect Leader hidden, the Elder and the Disciple standing, the screen clear.
        /// </summary>
        ResetForJump,
        /// <summary>The Prologue is over (spec G).</summary>
        End,
    }

    /// <summary>
    /// One thing <see cref="PrologueBeatModel"/> asks the scene to do. The model decides, the director (glue) does it;
    /// tests read the commands.
    /// </summary>
    public readonly struct PrologueCommand
    {
        /// <summary>What to do.</summary>
        public readonly PrologueCommandKind Kind;
        /// <summary>Sequence key (reported back when it ends) or CALL id.</summary>
        public readonly string Key;
        /// <summary>Dialogue ids of a sequence.</summary>
        public readonly IReadOnlyList<string> Lines;
        /// <summary>A sequence that may replace the one playing (P7-04 over P7-02, Q10).</summary>
        public readonly bool Interrupt;
        /// <summary>On / off, held, visible.</summary>
        public readonly bool Flag;
        /// <summary>A number: x, distance, health, seconds, charges.</summary>
        public readonly float Value;
        /// <summary>A second number (<see cref="PrologueCommandKind.DiscipleMove"/>: speed, u/s).</summary>
        public readonly float Value2;
        /// <summary>The enemy.</summary>
        public readonly PrologueEnemy Enemy;
        /// <summary>The arena.</summary>
        public readonly PrologueArena Arena;
        /// <summary>The sound.</summary>
        public readonly PrologueSound Sound;
        /// <summary>The hint.</summary>
        public readonly HintAction Hint;
        /// <summary>The shake.</summary>
        public readonly ShakeKind Shake;

        private PrologueCommand(PrologueCommandKind kind, string key = null, IReadOnlyList<string> lines = null,
            bool interrupt = false, bool flag = false, float value = 0f, PrologueEnemy enemy = default,
            PrologueArena arena = default, PrologueSound sound = default, HintAction hint = default,
            ShakeKind shake = default, float value2 = 0f)
        {
            Value2 = value2;
            Kind = kind;
            Key = key;
            Lines = lines;
            Interrupt = interrupt;
            Flag = flag;
            Value = value;
            Enemy = enemy;
            Arena = arena;
            Sound = sound;
            Hint = hint;
            Shake = shake;
        }

        /// <summary>A box sequence, reported back as <paramref name="key"/>.</summary>
        public static PrologueCommand Sequence(string key, bool interrupt, params string[] lines) =>
            new PrologueCommand(PrologueCommandKind.PlaySequence, key, lines, interrupt);
        /// <summary>A CALL.</summary>
        public static PrologueCommand Call(string id) => new PrologueCommand(PrologueCommandKind.PlayCall, id);
        /// <summary>A sound.</summary>
        public static PrologueCommand Play(PrologueSound s) => new PrologueCommand(PrologueCommandKind.Sound, sound: s);
        /// <summary>Walls on / off.</summary>
        public static PrologueCommand Walls(PrologueArena a, bool on) =>
            new PrologueCommand(PrologueCommandKind.Walls, flag: on, arena: a);
        /// <summary>Camera held on an arena.</summary>
        public static PrologueCommand CameraHold(PrologueArena a) => new PrologueCommand(PrologueCommandKind.CameraHold, arena: a);
        /// <summary>Camera follows again.</summary>
        public static PrologueCommand CameraRelease() => new PrologueCommand(PrologueCommandKind.CameraRelease);
        /// <summary>The Elder follows.</summary>
        public static PrologueCommand ElderFollow() => new PrologueCommand(PrologueCommandKind.ElderFollow);
        /// <summary>The Elder walks to x and stays.</summary>
        public static PrologueCommand ElderHold(float x) => new PrologueCommand(PrologueCommandKind.ElderHold, value: x);
        /// <summary>The Elder is put at x.</summary>
        public static PrologueCommand ElderPlace(float x) => new PrologueCommand(PrologueCommandKind.ElderPlace, value: x);
        /// <summary>The Elder is pushed back.</summary>
        public static PrologueCommand ElderPushBack(float d, int direction = -1) =>
            new PrologueCommand(PrologueCommandKind.ElderPushBack, value: d, value2: direction);
        /// <summary>The Elder falls.</summary>
        public static PrologueCommand ElderFall() => new PrologueCommand(PrologueCommandKind.ElderFall);
        /// <summary>Arm a hits2 hint.</summary>
        public static PrologueCommand ArmHits(HintAction h) => new PrologueCommand(PrologueCommandKind.ArmHits, hint: h);
        /// <summary>Hold / release new combos.</summary>
        public static PrologueCommand ComboHold(bool on) => new PrologueCommand(PrologueCommandKind.ComboHold, flag: on);
        /// <summary>An enemy out of (true) or into the fight.</summary>
        public static PrologueCommand EnemyHeld(PrologueEnemy e, bool held) =>
            new PrologueCommand(PrologueCommandKind.EnemyHeld, flag: held, enemy: e);
        /// <summary>An enemy shown / hidden.</summary>
        public static PrologueCommand EnemyShow(PrologueEnemy e, bool visible) =>
            new PrologueCommand(PrologueCommandKind.EnemyShow, flag: visible, enemy: e);
        /// <summary>An enemy reset at its start (held or not).</summary>
        public static PrologueCommand EnemyReset(PrologueEnemy e, bool held) =>
            new PrologueCommand(PrologueCommandKind.EnemyReset, flag: held, enemy: e);
        /// <summary>A Tell 1 preview.</summary>
        public static PrologueCommand PreviewTell1(PrologueEnemy e, float aheadSeconds) =>
            new PrologueCommand(PrologueCommandKind.PreviewTell1, value: aheadSeconds, enemy: e);
        /// <summary>Weapon CALLs on / off.</summary>
        public static PrologueCommand Callouts(bool on) => new PrologueCommand(PrologueCommandKind.Callouts, flag: on);
        /// <summary>Health set at once.</summary>
        public static PrologueCommand SetHealth(int value) => new PrologueCommand(PrologueCommandKind.SetHealth, value: value);
        /// <summary>Tea charges set.</summary>
        public static PrologueCommand RefillTea(int charges) => new PrologueCommand(PrologueCommandKind.RefillTea, value: charges);
        /// <summary>Full health and Tea.</summary>
        public static PrologueCommand RefillAll() => new PrologueCommand(PrologueCommandKind.RefillAll);
        /// <summary>Camera shake.</summary>
        public static PrologueCommand ShakeCamera(ShakeKind k) => new PrologueCommand(PrologueCommandKind.Shake, shake: k);
        /// <summary>The beam visual.</summary>
        public static PrologueCommand ShowBeam(float fallSeconds) =>
            new PrologueCommand(PrologueCommandKind.ShowBeam, value: fallSeconds);
        /// <summary>Beat 7: the Elder walks ahead to <paramref name="x"/>, then turns back.</summary>
        public static PrologueCommand ElderLead(float x, float speed) =>
            new PrologueCommand(PrologueCommandKind.ElderLead, value: x, value2: speed);
        /// <summary>Ends the sequence <paramref name="key"/> now.</summary>
        public static PrologueCommand StopSequence(string key) => new PrologueCommand(PrologueCommandKind.StopSequence, key);
        /// <summary>Dust and embers above the Elder.</summary>
        public static PrologueCommand Dust() => new PrologueCommand(PrologueCommandKind.Dust);
        /// <summary>The Disciple kneels for <paramref name="seconds"/>.</summary>
        public static PrologueCommand Kneel(float seconds) => new PrologueCommand(PrologueCommandKind.Kneel, value: seconds);
        /// <summary>Controls locked / unlocked.</summary>
        public static PrologueCommand LockControls(bool on) => new PrologueCommand(PrologueCommandKind.LockControls, flag: on);
        /// <summary>The Sect Leader appears.</summary>
        public static PrologueCommand SectLeader() => new PrologueCommand(PrologueCommandKind.SectLeader);
        /// <summary>The cut.</summary>
        public static PrologueCommand Slash() => new PrologueCommand(PrologueCommandKind.Slash);
        /// <summary>The Disciple falls.</summary>
        public static PrologueCommand DiscipleFall() => new PrologueCommand(PrologueCommandKind.DiscipleFall);
        /// <summary>Fade to black.</summary>
        public static PrologueCommand FadeToBlack(float seconds) =>
            new PrologueCommand(PrologueCommandKind.FadeToBlack, value: seconds);
        /// <summary>The Disciple moved.</summary>
        public static PrologueCommand MovePlayer(float x) => new PrologueCommand(PrologueCommandKind.MovePlayer, value: x);
        /// <summary><paramref name="e"/> appears at <paramref name="fromX"/> and runs in.</summary>
        public static PrologueCommand EnemyEnter(PrologueEnemy e, float fromX) =>
            new PrologueCommand(PrologueCommandKind.EnemyEnter, value: fromX, enemy: e);
        /// <summary>The Disciple walks to <paramref name="x"/> at <paramref name="speed"/>, then faces right or left.</summary>
        public static PrologueCommand DiscipleMove(float x, float speed, bool faceRight) =>
            new PrologueCommand(PrologueCommandKind.DiscipleMove, flag: faceRight, value: x, value2: speed);
        /// <summary>Reset before a debug jump.</summary>
        public static PrologueCommand ResetForJump() => new PrologueCommand(PrologueCommandKind.ResetForJump);
        /// <summary>The end.</summary>
        public static PrologueCommand End() => new PrologueCommand(PrologueCommandKind.End);

        /// <inheritdoc />
        public override string ToString()
        {
            switch (Kind)
            {
                case PrologueCommandKind.PlaySequence: return $"Sequence {Key} [{string.Join(", ", Lines)}]";
                case PrologueCommandKind.PlayCall: return $"Call {Key}";
                case PrologueCommandKind.Sound: return $"Sound {Sound}";
                case PrologueCommandKind.Walls: return $"Walls {Arena} {(Flag ? "on" : "off")}";
                case PrologueCommandKind.CameraHold: return $"CameraHold {Arena}";
                case PrologueCommandKind.EnemyHeld:
                case PrologueCommandKind.EnemyShow:
                case PrologueCommandKind.EnemyReset: return $"{Kind} {Enemy} {Flag}";
                case PrologueCommandKind.PreviewTell1: return $"PreviewTell1 {Enemy}";
                case PrologueCommandKind.EnemyEnter: return $"EnemyEnter {Enemy} from {Value:0.##}";
                case PrologueCommandKind.DiscipleMove: return $"DiscipleMove to {Value:0.##} at {Value2:0.##}";
                case PrologueCommandKind.ArmHits: return $"ArmHits {Hint}";
                default: return $"{Kind} {(Flag ? "on " : "")}{(Value != 0f ? Value.ToString("0.##") : "")}".TrimEnd();
            }
        }
    }
}
