using System;
using System.Collections.Generic;
using Sightless.Settings;
using Sightless.UI.Menu;

namespace Sightless.Calibration
{
    /// <summary>The sounds the calibration makes, on the raw dsp clock (the audio clock that keeps running in a paused game).</summary>
    public interface ICalibrationAudio
    {
        /// <summary>Plays a bell now, panned to <paramref name="pan"/> (-1 left … 1 right).</summary>
        void PlayBell(float pan);
        /// <summary>The short sound after an answer (no right or wrong).</summary>
        void PlayFeedback();
        /// <summary>Schedules a metronome tick at the dsp time <paramref name="dspTime"/>; a count-in tick has another pitch.</summary>
        void ScheduleTick(double dspTime, bool countIn);
        /// <summary>Silences everything scheduled or sounding.</summary>
        void StopAll();
    }

    /// <summary>Where the calibration is.</summary>
    public enum CalibrationState
    {
        /// <summary>The headphones text, before the first bell.</summary>
        BellIntro,
        /// <summary>A bell sounded; waiting for A / D.</summary>
        BellWait,
        /// <summary>An answer was given; the next bell comes after the gap.</summary>
        BellGap,
        /// <summary>"Your left and right may be swapped": Swap channels / Keep.</summary>
        SwapPrompt,
        /// <summary>The "press on each tick" text, before the count-in.</summary>
        LatencyIntro,
        /// <summary>Count-in and measured ticks.</summary>
        LatencyRunning,
        /// <summary>Too few presses: the step repeats.</summary>
        TooFew,
        /// <summary>"Your delay: N ms": Accept / Retry.</summary>
        LatencyResult,
        /// <summary>"Ready."</summary>
        Ready,
        /// <summary>Over (finished or skipped).</summary>
        Finished,
    }

    /// <summary>
    /// The calibration of GDD 3.4 as a state machine (DEV-11), with no audio or drawing of its own: it plays through
    /// <see cref="ICalibrationAudio"/>, reads time from <see cref="Tick"/> (dsp seconds) and presses from
    /// <see cref="ActionPressed"/>, and says what to draw (<see cref="Title"/>, <see cref="Body"/>, <see cref="Lines"/>,
    /// <see cref="Hint"/>). Step 1 is four bells to answer with A / D; two or more wrong offers to swap the channels. Step 2 is
    /// a 100 BPM metronome (4 count-in ticks, 8 measured) to press on with any action key; the offset is the mean delay, saved
    /// when accepted. Every moment can be skipped (Esc or a menu item): the offset is kept and the flag is set, so the
    /// calibration is not asked again.
    /// </summary>
    public sealed class CalibrationFlow
    {
        /// <summary>Seconds of the headphones text before the first bell.</summary>
        public const double BELL_INTRO_SECONDS = 1.5;
        /// <summary>Seconds from an answer to the next bell.</summary>
        public const double BELL_GAP_SECONDS = 0.8;
        /// <summary>Seconds of the "press on each tick" text before the count-in.</summary>
        public const double LATENCY_INTRO_SECONDS = 1.8;
        /// <summary>Beats per minute of the metronome.</summary>
        public const double BPM = 100.0;
        /// <summary>Count-in ticks (not counted).</summary>
        public const int COUNT_IN_TICKS = 4;
        /// <summary>Measured ticks.</summary>
        public const int MEASURED_TICKS = 8;
        /// <summary>Ticks are handed to the audio this far ahead (s).</summary>
        public const double SCHEDULE_AHEAD_SECONDS = 0.5;
        /// <summary>Seconds after the last tick before the run is judged (late presses still count).</summary>
        public const double SETTLE_SECONDS = 0.5;
        /// <summary>Seconds the "too few" message stays.</summary>
        public const double TOO_FEW_SECONDS = 2.0;
        /// <summary>Seconds "Ready." stays.</summary>
        public const double READY_SECONDS = 1.2;
        /// <summary>The metronome period (s).</summary>
        public const double PERIOD_SECONDS = 60.0 / BPM;

        private const string HINT_ANSWER = "A / Left = left bell     D / Right = right bell     Esc skip";
        private const string HINT_MENU = "W/S choose     E confirm     Esc skip";
        private const string HINT_PRESS = "J  K  Space  Mouse buttons     Esc skip";

        private readonly GameSettings _settings;
        private readonly ICalibrationAudio _audio;
        private readonly Random _rng;
        private readonly List<BellSide> _answers = new List<BellSide>();
        private readonly List<double> _presses = new List<double>();
        private readonly List<double> _measuredTicks = new List<double>();
        private BellSide[] _bells = Array.Empty<BellSide>();
        private int _bellIndex;
        private int _swapRuns;
        private double _now;
        private double _nextAt;
        private double _firstTick;
        private int _scheduled;
        private int _selected;
        private LatencyResult _result;

        /// <summary>Raised once when the flow is over; the argument is true when it was skipped.</summary>
        public event Action<bool> Finished;

        /// <summary>Creates the flow over <paramref name="settings"/> (where the swap and the offset go).</summary>
        public CalibrationFlow(GameSettings settings, ICalibrationAudio audio, Random rng = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _rng = rng ?? new Random();
        }

        /// <summary>Where the flow is.</summary>
        public CalibrationState State { get; private set; } = CalibrationState.Finished;
        /// <summary>True once over.</summary>
        public bool IsFinished => State == CalibrationState.Finished;
        /// <summary>True when it ended by a skip.</summary>
        public bool WasSkipped { get; private set; }
        /// <summary>Changes whenever what is drawn changed.</summary>
        public int Revision { get; private set; }
        /// <summary>Bells of the current run.</summary>
        public IReadOnlyList<BellSide> Bells => _bells;
        /// <summary>The result of the last latency run.</summary>
        public LatencyResult LastResult => _result;
        /// <summary>The menu line the cursor is on (the prompts).</summary>
        public int Selected => _selected;
        /// <summary>Times (dsp s) of the measured ticks of the current run.</summary>
        public IReadOnlyList<double> MeasuredTicks => _measuredTicks;

        /// <summary>Title of the page.</summary>
        public string Title
        {
            get
            {
                switch (State)
                {
                    case CalibrationState.BellIntro:
                    case CalibrationState.BellWait:
                    case CalibrationState.BellGap:
                    case CalibrationState.SwapPrompt:
                        return "Calibration 1 / 2";
                    case CalibrationState.Ready: return "Calibration";
                    default: return "Calibration 2 / 2";
                }
            }
        }

        /// <summary>The paragraph under the title.</summary>
        public string Body
        {
            get
            {
                switch (State)
                {
                    case CalibrationState.BellIntro:
                    case CalibrationState.BellWait:
                    case CalibrationState.BellGap:
                        return "Put on your headphones. Strike toward the bell.";
                    case CalibrationState.SwapPrompt: return "Your left and right may be swapped.";
                    case CalibrationState.LatencyIntro:
                    case CalibrationState.LatencyRunning:
                        return "Press any action key on each tick.";
                    case CalibrationState.TooFew: return "Too few presses. Try again.";
                    case CalibrationState.LatencyResult:
                        return "Your delay: " + _result.OffsetMs + " ms" + (_result.ShowWirelessAdvice
                            ? "\nWireless headphones add delay. Wired headphones are recommended." : string.Empty);
                    case CalibrationState.Ready: return "Ready.";
                    default: return string.Empty;
                }
            }
        }

        /// <summary>The menu lines of the prompts (none while a step runs).</summary>
        public IReadOnlyList<MenuLine> Lines
        {
            get
            {
                switch (State)
                {
                    case CalibrationState.SwapPrompt: return Choices("Swap channels", "Keep", "Skip");
                    case CalibrationState.LatencyResult: return Choices("Accept", "Retry", "Skip");
                    default: return Array.Empty<MenuLine>();
                }
            }
        }

        /// <summary>The line at the bottom.</summary>
        public string Hint
        {
            get
            {
                switch (State)
                {
                    case CalibrationState.BellIntro:
                    case CalibrationState.BellWait:
                    case CalibrationState.BellGap: return HINT_ANSWER;
                    case CalibrationState.LatencyIntro:
                    case CalibrationState.LatencyRunning: return HINT_PRESS;
                    case CalibrationState.SwapPrompt:
                    case CalibrationState.LatencyResult: return HINT_MENU;
                    default: return "Esc skip";
                }
            }
        }

        private List<MenuLine> Choices(params string[] labels)
        {
            var lines = new List<MenuLine>(labels.Length);
            for (int i = 0; i < labels.Length; i++) lines.Add(new MenuLine(labels[i], null, i == _selected));
            return lines;
        }

        /// <summary>Starts at step 1. <paramref name="now"/> is the raw dsp time.</summary>
        public void Start(double now)
        {
            _now = now;
            _swapRuns = 0;
            BeginBells();
        }

        private void BeginBells()
        {
            _bells = BellTest.Generate(_rng);
            _answers.Clear();
            _bellIndex = 0;
            Enter(CalibrationState.BellIntro, _now + BELL_INTRO_SECONDS);
        }

        private void BeginLatency()
        {
            _presses.Clear();
            _measuredTicks.Clear();
            _scheduled = 0;
            Enter(CalibrationState.LatencyIntro, _now + LATENCY_INTRO_SECONDS);
        }

        private void Enter(CalibrationState state, double nextAt)
        {
            State = state;
            _nextAt = nextAt;
            _selected = 0;
            Revision++;
        }

        /// <summary>Advances to <paramref name="now"/> (raw dsp seconds): plays what is due.</summary>
        public void Tick(double now)
        {
            _now = now;
            switch (State)
            {
                case CalibrationState.BellIntro:
                case CalibrationState.BellGap:
                    if (now >= _nextAt) SoundBell();
                    break;
                case CalibrationState.LatencyIntro:
                    if (now >= _nextAt)
                    {
                        _firstTick = now + 1.0;
                        for (int i = 0; i < MEASURED_TICKS; i++)
                            _measuredTicks.Add(LatencyMath.TickTime(COUNT_IN_TICKS + i, _firstTick, PERIOD_SECONDS));
                        State = CalibrationState.LatencyRunning;
                        Revision++;
                        goto case CalibrationState.LatencyRunning;
                    }
                    break;
                case CalibrationState.LatencyRunning:
                    ScheduleTicks(now);
                    if (now >= LatencyMath.TickTime(COUNT_IN_TICKS + MEASURED_TICKS - 1, _firstTick, PERIOD_SECONDS) + SETTLE_SECONDS)
                        Judge();
                    break;
                case CalibrationState.TooFew:
                    if (now >= _nextAt) BeginLatency();
                    break;
                case CalibrationState.Ready:
                    if (now >= _nextAt) Finish(false);
                    break;
            }
        }

        private void SoundBell()
        {
            _audio.PlayBell(BellTest.Pan(_bells[_bellIndex], _settings.SwapChannels));
            State = CalibrationState.BellWait;
        }

        private void ScheduleTicks(double now)
        {
            int total = COUNT_IN_TICKS + MEASURED_TICKS;
            while (_scheduled < total
                   && LatencyMath.TickTime(_scheduled, _firstTick, PERIOD_SECONDS) <= now + SCHEDULE_AHEAD_SECONDS)
            {
                _audio.ScheduleTick(LatencyMath.TickTime(_scheduled, _firstTick, PERIOD_SECONDS), _scheduled < COUNT_IN_TICKS);
                _scheduled++;
            }
        }

        private void Judge()
        {
            _result = LatencyMath.Evaluate(_measuredTicks, _presses);
            if (_result.TooFew) Enter(CalibrationState.TooFew, _now + TOO_FEW_SECONDS);
            else Enter(CalibrationState.LatencyResult, double.PositiveInfinity);
        }

        /// <summary>The player answered a bell: left (A / ←) or right (D / →). Ignored when no bell is waiting.</summary>
        public void Answer(BellSide side)
        {
            if (State != CalibrationState.BellWait) return;
            _answers.Add(side);
            _audio.PlayFeedback();
            _bellIndex++;
            if (_bellIndex < _bells.Length)
            {
                Enter(CalibrationState.BellGap, _now + BELL_GAP_SECONDS);
                return;
            }
            int wrong = BellTest.CountWrong(_bells, _answers);
            // After the one extra run that a swap buys, go on whatever it showed: never an endless loop.
            if (BellTest.OffersSwap(wrong) && _swapRuns == 0) Enter(CalibrationState.SwapPrompt, double.PositiveInfinity);
            else BeginLatency();
        }

        /// <summary>An action key was pressed at <paramref name="rawDspTime"/> (the input's dsp timestamp). Only counts while ticking.</summary>
        public void ActionPressed(double rawDspTime)
        {
            if (State == CalibrationState.LatencyRunning) _presses.Add(rawDspTime);
        }

        /// <summary>Moves the cursor of a prompt (−1 up, +1 down).</summary>
        public void Move(int dy)
        {
            int n = Lines.Count;
            if (n == 0 || dy == 0) return;
            _selected = ((_selected + Math.Sign(dy)) % n + n) % n;
            Revision++;
        }

        /// <summary>E / Enter / Space: takes the line the cursor is on in a prompt.</summary>
        public void Confirm()
        {
            if (State == CalibrationState.SwapPrompt)
            {
                switch (_selected)
                {
                    case 0:
                        _settings.SetSwapChannels(!_settings.SwapChannels);
                        _swapRuns++;
                        BeginBells();
                        break;
                    case 1:
                        BeginLatency();
                        break;
                    default:
                        Skip();
                        break;
                }
            }
            else if (State == CalibrationState.LatencyResult)
            {
                switch (_selected)
                {
                    case 0:
                        _settings.SetAudioOffset(_result.OffsetMs);
                        Enter(CalibrationState.Ready, _now + READY_SECONDS);
                        break;
                    case 1:
                        BeginLatency();
                        break;
                    default:
                        Skip();
                        break;
                }
            }
        }

        /// <summary>Skips what is left (Esc or the menu item): the offset stays as it is and the calibration counts as done.</summary>
        public void Skip()
        {
            if (State == CalibrationState.Finished) return;
            _settings.MarkCalibrated();
            Finish(true);
        }

        private void Finish(bool skipped)
        {
            _audio.StopAll();
            WasSkipped = skipped;
            State = CalibrationState.Finished;
            Revision++;
            Finished?.Invoke(skipped);
        }
    }
}
