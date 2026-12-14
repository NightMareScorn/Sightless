using System;
using System.Collections.Generic;
using Sightless.Combat;

namespace Sightless.Dialogue
{
    /// <summary>A hint timer fired: show <see cref="LineId"/> again (TALK, no lock) with its key icon (Q5).</summary>
    public readonly struct HintRepeat
    {
        /// <summary>The line to show again.</summary>
        public readonly string LineId;
        /// <summary>The action whose key the icon shows.</summary>
        public readonly HintAction Action;

        /// <summary>Creates a request.</summary>
        public HintRepeat(string lineId, HintAction action)
        {
            LineId = lineId;
            Action = action;
        }
    }

    /// <summary>
    /// When a key icon shows next to a line (GDD 5.2, 2.9; DEV-06 spec E; Q5–Q7). Pure; the glue feeds it hits, right
    /// answers, movement and actions, and the time.
    /// <list type="bullet">
    /// <item><c>Parry / Dodge / Strike : hitsN</c>: once armed (<see cref="ArmHits"/>), each real hit answered by that
    /// response counts (DEV-28: every ordinary weapon → Parry; Dodge for a boss's dangerous attack). From the Nth hit on, every showing of that CALL has the
    /// icon, until the first right answer (Perfect or Partial with the matching response) made while the icon is on (Q7);
    /// then never again until <see cref="ResetAll"/> or the next <see cref="ArmHits"/>.</item>
    /// <item><c>Jump / Tap : idleN</c>: N s without moving or jumping since the line appeared → show it again with the icon,
    /// and again every N s of standing still, until the action is done (Q5).</item>
    /// <item><c>Tea : waitN</c>: N s after the line appeared without the action → the icon (and the line once more if it
    /// has closed); doing the action turns it off.</item>
    /// <item>Idle and wait timers only run while no dialogue locks the controls (Q6): they restart when the lock ends.</item>
    /// </list>
    /// </summary>
    public sealed class DialogueHintTracker
    {
        private sealed class HitsCounter
        {
            public bool Armed;
            public int Required = 2;
            public int Hits;
            public bool Answered;
            public bool IconOn => Armed && !Answered && Hits >= Required;
        }

        private sealed class Timer
        {
            public string LineId;
            public DialogueHint Hint;
            public double Since;
            public bool Fired;
            public bool IconOn;
        }

        private readonly Dictionary<HintAction, HitsCounter> _hits = new Dictionary<HintAction, HitsCounter>
        {
            [HintAction.Parry] = new HitsCounter(),
            [HintAction.Dodge] = new HitsCounter(),
            [HintAction.Strike] = new HitsCounter(),
        };
        private readonly List<Timer> _timers = new List<Timer>();
        private bool _wasLocked;

        /// <summary>The hint action taught for an attack answered by <paramref name="response"/>.</summary>
        public static HintAction ActionFor(CombatResponse response)
        {
            switch (response)
            {
                case CombatResponse.Dodge: return HintAction.Dodge;
                case CombatResponse.Strike: return HintAction.Strike;
                default: return HintAction.Parry;
            }
        }

        /// <summary>
        /// Starts counting hits for <paramref name="action"/> (Parry, Dodge or Strike) from 0, the icon from the
        /// <paramref name="required"/>th hit (level builders call it at the start of a beat).
        /// </summary>
        public void ArmHits(HintAction action, int required = 2)
        {
            if (!_hits.TryGetValue(action, out HitsCounter c)) return;
            c.Armed = true;
            c.Required = Math.Max(1, required);
            c.Hits = 0;
            c.Answered = false;
        }

        /// <summary>Stops counting hits for <paramref name="action"/> (its icon goes off).</summary>
        public void DisarmHits(HintAction action)
        {
            if (_hits.TryGetValue(action, out HitsCounter c)) c.Armed = false;
        }

        /// <summary>Every hit counter back to 0 (still armed) and every idle / wait timer dropped.</summary>
        public void ResetAll()
        {
            foreach (HitsCounter c in _hits.Values)
            {
                c.Hits = 0;
                c.Answered = false;
            }
            _timers.Clear();
        }

        /// <summary>A real hit taken (<c>CombatDirector.PlayerHit</c>) from an attack answered by <paramref name="response"/>.</summary>
        public void OnPlayerHit(CombatResponse response)
        {
            HitsCounter c = _hits[ActionFor(response)];
            if (c.Armed && !c.Answered) c.Hits++;
        }

        /// <summary>A Perfect or Partial with the right response for its weapon.</summary>
        public void OnCorrectAnswer(CombatResponse response)
        {
            HitsCounter c = _hits[ActionFor(response)];
            if (c.IconOn) c.Answered = true;
        }

        /// <summary>Hits counted for <paramref name="action"/>.</summary>
        public int HitsOf(HintAction action) => _hits.TryGetValue(action, out HitsCounter c) ? c.Hits : 0;
        /// <summary>Hits needed for the icon of <paramref name="action"/>.</summary>
        public int RequiredOf(HintAction action) => _hits.TryGetValue(action, out HitsCounter c) ? c.Required : 0;
        /// <summary>True while hits are counted for <paramref name="action"/>.</summary>
        public bool IsArmed(HintAction action) => _hits.TryGetValue(action, out HitsCounter c) && c.Armed;
        /// <summary>True once <paramref name="action"/> was answered right with its icon on.</summary>
        public bool IsAnswered(HintAction action) => _hits.TryGetValue(action, out HitsCounter c) && c.Answered;
        /// <summary>True when CALLs teaching <paramref name="action"/> show the icon.</summary>
        public bool HitsIconOn(HintAction action) => _hits.TryGetValue(action, out HitsCounter c) && c.IconOn;

        /// <summary>
        /// A line with an idle / wait hint appeared at <paramref name="now"/>: its timer starts (or restarts). Lines with
        /// other hints are ignored.
        /// </summary>
        public void StartTimer(DialogueLine line, double now)
        {
            if (line == null || !line.Hint.HasHint || line.Hint.Condition == HintCondition.Hits) return;
            Timer t = Find(line.Id);
            if (t == null)
            {
                t = new Timer { LineId = line.Id };
                _timers.Add(t);
            }
            t.Hint = line.Hint;
            t.Since = now;
            t.Fired = false;
            t.IconOn = false;
        }

        /// <summary>Movement or jump input at <paramref name="now"/>: idle timers start again.</summary>
        public void OnIdleBreak(double now)
        {
            foreach (Timer t in _timers)
                if (t.Hint.Condition == HintCondition.Idle) t.Since = now;
        }

        /// <summary>The player did <paramref name="action"/>: its idle / wait hints are done (icons off, no more repeats).</summary>
        public void OnAction(HintAction action) => _timers.RemoveAll(t => t.Hint.Action == action);

        /// <summary>
        /// One frame. <paramref name="lockedByDialogue"/>: a dialogue locks the controls (timers wait and restart when it
        /// ends). Lines to show again are added to <paramref name="repeats"/> (may be null).
        /// </summary>
        public void Tick(double now, bool lockedByDialogue, List<HintRepeat> repeats)
        {
            if (lockedByDialogue || _wasLocked)
            {
                foreach (Timer t in _timers) t.Since = now;
                _wasLocked = lockedByDialogue;
                return;
            }
            foreach (Timer t in _timers)
            {
                if (now - t.Since < t.Hint.Amount - 1e-6) continue;
                if (t.Hint.Condition == HintCondition.Idle)
                {
                    t.IconOn = true;
                    t.Since = now; // again after another N s standing still
                    repeats?.Add(new HintRepeat(t.LineId, t.Hint.Action));
                }
                else if (!t.Fired)
                {
                    t.Fired = true;
                    t.IconOn = true;
                    repeats?.Add(new HintRepeat(t.LineId, t.Hint.Action));
                }
            }
        }

        /// <summary>True when <paramref name="line"/> shows its key icon now.</summary>
        public bool ShowsIcon(DialogueLine line)
        {
            if (line == null || !line.Hint.HasHint) return false;
            if (line.Hint.Condition == HintCondition.Hits) return HitsIconOn(line.Hint.Action);
            Timer t = Find(line.Id);
            return t != null && t.IconOn;
        }

        /// <summary>True while <paramref name="lineId"/> has an idle / wait timer running.</summary>
        public bool HasTimer(string lineId) => Find(lineId) != null;

        private Timer Find(string id)
        {
            foreach (Timer t in _timers)
                if (t.LineId == id) return t;
            return null;
        }
    }
}
