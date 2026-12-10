using System;
using System.Collections.Generic;

namespace Sightless.Dialogue
{
    /// <summary>
    /// The dialogue box state machine for one sequence of lines (GDD 3.6, 6.4; DEV-06 spec B, C; Q11, Q15). Pure: the
    /// caller passes unscaled time and the E / Enter presses.
    /// <list type="bullet">
    /// <item>TALK / TEACH / CHOICE type out at 40 characters/s with a blip every 2 counted characters. The first press
    /// shows the rest (blips stop).</item>
    /// <item>TALK: a second press moves on; a TALK with <c>lock = no</c> also moves on by itself 2.5 s after it is
    /// complete.</item>
    /// <item>TEACH: moves on by itself 1.2 s after it is complete; a press only shows the rest (Q11).</item>
    /// <item>CHOICE: once complete, A / D (or ← / →) pick a button and a press confirms; a CHOICE without labels waits for
    /// <see cref="Answer"/> from the caller (S1-01, Q2).</item>
    /// <item>A CALL inside a sequence shows whole with one blip and moves on after 1.0 s (normally CALLs go to
    /// <see cref="CallChannel"/>).</item>
    /// <item>Holding E for 1 s (counted from the press) skips the lines read before that press, stopping at the first
    /// unread line or a CHOICE, or ending the sequence (Q15). To skip again, release and hold again.</item>
    /// <item>A sequence with any <c>lock = yes</c> line locks the controls until it ends (spec C).</item>
    /// </list>
    /// </summary>
    public sealed class DialogueSequence
    {
        private const double TIME_EPS = 1e-6; // settings are floats (1.2f is 1.2000000477)
        private readonly ReadLineSet _read;
        private readonly Typewriter _typer = new Typewriter();
        private readonly BlipCounter _blips = new BlipCounter();
        private readonly List<DialogueLine> _lines = new List<DialogueLine>();
        private int _index = -1;
        private bool _completedRaised;
        private bool _locking;
        private bool _callBlipPending;

        private bool _holdArmed;
        private double _holdStart;
        private HashSet<string> _readAtHold;

        /// <summary>Creates a sequence player remembering read lines in <paramref name="read"/> (shared per session).</summary>
        public DialogueSequence(DialogueSettings settings, ReadLineSet read = null)
        {
            Settings = settings;
            _read = read ?? new ReadLineSet();
        }

        /// <summary>Timing values (may change live).</summary>
        public DialogueSettings Settings { get; set; }
        /// <summary>The lines read this session.</summary>
        public ReadLineSet Read => _read;

        /// <summary>A line started (line, index in the sequence).</summary>
        public event Action<DialogueLine, int> LineStarted;
        /// <summary>A line is fully shown (and now counts as read).</summary>
        public event Action<DialogueLine> LineCompleted;
        /// <summary>A CHOICE was answered (line, 0 = first button / left, 1 = second / right).</summary>
        public event Action<DialogueLine, int> ChoiceMade;
        /// <summary>The sequence ended (last line done, skipped to the end, or <see cref="Stop"/>).</summary>
        public event Action Finished;

        /// <summary>True while a line is shown.</summary>
        public bool IsActive => _index >= 0 && _index < _lines.Count;
        /// <summary>The line shown, or null.</summary>
        public DialogueLine Current => IsActive ? _lines[_index] : null;
        /// <summary>Index of the line shown, −1 when idle.</summary>
        public int Index => IsActive ? _index : -1;
        /// <summary>Lines in the sequence.</summary>
        public int Count => _lines.Count;
        /// <summary>True while the sequence holds a <c>lock = yes</c> line: controls are locked until it ends.</summary>
        public bool IsLocking => IsActive && _locking;
        /// <summary>True while a box line is shown: E / Enter belongs to the dialogue, not to interaction (spec C).</summary>
        public bool CapturesInteract => IsActive;
        /// <summary>Selected CHOICE button (0 or 1).</summary>
        public int ChoiceIndex { get; private set; }
        /// <summary>True when the line was revealed with a press.</summary>
        public bool WasRevealed => IsActive && _typer.WasRevealed;

        /// <summary>Characters of the current line shown at <paramref name="now"/>.</summary>
        public int VisibleCount(double now) => IsActive ? _typer.VisibleCount(now) : 0;

        /// <summary>The visible part of the current line's text.</summary>
        public string VisibleText(double now)
        {
            DialogueLine l = Current;
            if (l == null) return string.Empty;
            int n = _typer.VisibleCount(now);
            return n >= l.Text.Length ? l.Text : l.Text.Substring(0, n);
        }

        /// <summary>True when the current line is fully shown.</summary>
        public bool IsLineComplete(double now) => IsActive && _typer.IsComplete(now);

        /// <summary>True when the buttons of a CHOICE are up (complete and labelled).</summary>
        public bool ShowsChoiceButtons(double now) =>
            IsActive && Current.Mode == DialogueMode.Choice && Current.ChoiceLabels.Length > 0 && _typer.IsComplete(now);

        /// <summary>Plays <paramref name="lines"/> from the first, replacing whatever was shown (no Finished for it).</summary>
        public void Play(IReadOnlyList<DialogueLine> lines, double now)
        {
            _lines.Clear();
            _locking = false;
            if (lines != null)
                foreach (DialogueLine l in lines)
                    if (l != null)
                    {
                        _lines.Add(l);
                        _locking |= l.LocksControls;
                    }
            _holdArmed = false;
            _index = -1;
            if (_lines.Count == 0)
            {
                Finished?.Invoke();
                return;
            }
            StartLine(0, now);
        }

        /// <summary>Ends the sequence now (raises <see cref="Finished"/> when one was playing).</summary>
        public void Stop()
        {
            if (!IsActive) return;
            _index = -1;
            _lines.Clear();
            _locking = false;
            _holdArmed = false;
            Finished?.Invoke();
        }

        /// <summary>
        /// One frame: returns the blips to play now (0 or 1). <paramref name="advanceHeld"/>: E / Enter is down (for the
        /// 1 s skip). Moves TEACH / unlocked TALK / CALL lines on when their time is up.
        /// </summary>
        public int Tick(double now, bool advanceHeld)
        {
            if (!IsActive) return 0;
            if (!advanceHeld) _holdArmed = false;
            else if (_holdArmed && now - _holdStart >= Settings.skipHoldSeconds - TIME_EPS)
            {
                _holdArmed = false;
                SkipRead(now);
                if (!IsActive) return 0;
            }

            DialogueLine line = Current;
            int blips = 0;
            if (line.Mode == DialogueMode.Call)
            {
                if (_callBlipPending)
                {
                    _callBlipPending = false;
                    blips = 1;
                }
            }
            else
            {
                blips = _blips.Advance(BlipRule.CountedIn(line.Text, _typer.VisibleCount(now)));
            }

            if (!_typer.IsComplete(now)) return blips;
            RaiseCompleted();

            double after = now - _typer.CompletedAt;
            switch (line.Mode)
            {
                case DialogueMode.Teach when after >= Settings.teachAdvanceSeconds - TIME_EPS:
                    Next(now);
                    break;
                case DialogueMode.Talk when !line.LocksControls && after >= Settings.talkAutoCloseSeconds - TIME_EPS:
                    Next(now);
                    break;
                case DialogueMode.Call when now - _typer.StartTime >= Settings.callSeconds - TIME_EPS:
                    Next(now);
                    break;
            }
            return blips;
        }

        /// <summary>
        /// E / Enter pressed. First press on a line still typing: show the rest. On a complete line: TALK / CALL move on,
        /// CHOICE confirms the selected button (when labelled), TEACH waits for its own time. Also starts the 1 s hold.
        /// </summary>
        public void PressAdvance(double now)
        {
            if (!IsActive) return;
            _holdArmed = true;
            _holdStart = now;
            _readAtHold = _read.Snapshot();

            DialogueLine line = Current;
            if (!_typer.IsComplete(now))
            {
                _typer.RevealAll(now);
                _blips.Stop();
                RaiseCompleted();
                return;
            }
            switch (line.Mode)
            {
                case DialogueMode.Talk:
                case DialogueMode.Call:
                    Next(now);
                    break;
                case DialogueMode.Choice:
                    if (line.ChoiceLabels.Length > 0) Choose(ChoiceIndex, now);
                    break;
            }
        }

        /// <summary>A / D or ← / →: −1 selects the first button, +1 the second. Only while the buttons are up.</summary>
        public void MoveChoice(int direction, double now)
        {
            if (!ShowsChoiceButtons(now) || direction == 0) return;
            ChoiceIndex = direction < 0 ? 0 : Math.Min(1, Current.ChoiceLabels.Length - 1);
        }

        /// <summary>Confirms the selected button (same as a press on a complete, labelled CHOICE).</summary>
        public bool ConfirmChoice(double now)
        {
            if (!ShowsChoiceButtons(now)) return false;
            Choose(ChoiceIndex, now);
            return true;
        }

        /// <summary>
        /// Answers the current CHOICE with <paramref name="index"/> (a mouse click on a button, or the caller for a CHOICE
        /// without labels such as S1-01). False when the current line is not a CHOICE or the index is out of range.
        /// </summary>
        public bool Answer(int index, double now)
        {
            if (!IsActive || Current.Mode != DialogueMode.Choice || index < 0) return false;
            int labels = Current.ChoiceLabels.Length;
            if (labels > 0 && index >= labels) return false;
            if (!_typer.IsComplete(now))
            {
                _typer.RevealAll(now);
                _blips.Stop();
                RaiseCompleted();
            }
            Choose(index, now);
            return true;
        }

        private void Choose(int index, double now)
        {
            DialogueLine line = Current;
            ChoiceIndex = index;
            ChoiceMade?.Invoke(line, index);
            if (ReferenceEquals(Current, line)) Next(now); // a listener may have started something else
        }

        private void SkipRead(double now)
        {
            int i = _index;
            while (i < _lines.Count && _lines[i].Mode != DialogueMode.Choice && _readAtHold != null
                   && _readAtHold.Contains(_lines[i].Id))
                i++;
            if (i == _index) return; // the current line was not read before the press
            if (i >= _lines.Count) Finish();
            else StartLine(i, now);
        }

        private void Next(double now)
        {
            if (_index + 1 >= _lines.Count) Finish();
            else StartLine(_index + 1, now);
        }

        private void Finish()
        {
            _index = -1;
            _lines.Clear();
            _locking = false;
            _holdArmed = false;
            Finished?.Invoke();
        }

        private void StartLine(int index, double now)
        {
            _index = index;
            DialogueLine line = _lines[index];
            _completedRaised = false;
            ChoiceIndex = 0;
            _blips.Reset();
            _blips.CharactersPerBlip = Settings.charactersPerBlip;
            _typer.Start(line.Text.Length, now, Settings.charactersPerSecond);
            _callBlipPending = line.Mode == DialogueMode.Call;
            if (line.Mode == DialogueMode.Call) _typer.RevealAll(now);
            LineStarted?.Invoke(line, index);
        }

        private void RaiseCompleted()
        {
            if (_completedRaised || !IsActive) return;
            _completedRaised = true;
            DialogueLine line = Current;
            _read.Add(line.Id);
            LineCompleted?.Invoke(line);
        }
    }
}
