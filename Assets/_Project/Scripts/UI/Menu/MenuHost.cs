using System;
using System.Collections.Generic;
using Sightless.Calibration;
using Sightless.Settings;
using UnityEngine;

namespace Sightless.UI.Menu
{
    /// <summary>One page of a menu (the pause list, Settings, the calibration). Pages draw themselves on <see cref="MenuHost.Screen"/>.</summary>
    public interface IMenuPage
    {
        /// <summary>The page became the current one (opened, or the page above it closed): draw it.</summary>
        void Enter(MenuHost host);
        /// <summary>A step: x = -1 left, +1 right; y = -1 up, +1 down.</summary>
        void Move(int x, int y);
        /// <summary>E / Enter / Space.</summary>
        void Confirm();
        /// <summary>Esc.</summary>
        void Back();
        /// <summary>Every frame while current; <paramref name="unscaledDeltaTime"/> runs on in a paused game.</summary>
        void Tick(float unscaledDeltaTime);
        /// <summary>The page left the host (closed, or another page opened over it).</summary>
        void Exit();
    }

    /// <summary>A page that sometimes keeps the menu sounds (cursor move, confirm) quiet, such as the calibration while it listens.</summary>
    public interface IMenuSoundControl
    {
        /// <summary>False while the page must hear nothing but its own sounds.</summary>
        bool PlaysMenuSounds { get; }
    }

    /// <summary>
    /// Runs a stack of <see cref="IMenuPage"/>s on one <see cref="MenuScreen"/> with one <see cref="MenuInput"/>. The pause menu is
    /// one host; the main menu and the ending (DEV-17) each have their own.
    /// </summary>
    public sealed class MenuHost : MonoBehaviour
    {
        private readonly Stack<IMenuPage> _pages = new Stack<IMenuPage>();
        private MenuInput _input;
        private MenuScreen _screen;
        private AudioSource _ui;

        /// <summary>The screen the pages draw on.</summary>
        public MenuScreen Screen => _screen != null ? _screen : _screen = MenuScreen.Create(transform);

        /// <summary>True while a page is open.</summary>
        public bool IsOpen => _pages.Count > 0;

        /// <summary>Pages open (1 = only the first).</summary>
        public int Depth => _pages.Count;

        /// <summary>The frame in which a page was last closed by Back (a pause toggle in that frame must not also act).</summary>
        public int LastBackFrame { get; private set; } = -1;

        /// <summary>The page on top.</summary>
        public IMenuPage Current => _pages.Count > 0 ? _pages.Peek() : null;

        /// <summary>Raised when the last page closed.</summary>
        public event Action Closed;

        /// <summary>Makes a host on a new GameObject under <paramref name="parent"/>.</summary>
        public static MenuHost Create(Transform parent)
        {
            var go = new GameObject("Menu host");
            go.transform.SetParent(parent, false);
            return go.AddComponent<MenuHost>();
        }

        private MenuInput Input
        {
            get
            {
                if (_input != null) return _input;
                _input = new MenuInput();
                _input.Moved += (x, y) =>
                {
                    PlayMenuSound(confirm: false);
                    Current?.Move(x, y);
                };
                _input.Confirmed += () =>
                {
                    PlayMenuSound(confirm: true);
                    Current?.Confirm();
                };
                _input.Backed += OnBack;
                return _input;
            }
        }

        private void OnDestroy() => _input?.Dispose();

        /// <summary>Opens <paramref name="root"/> as the first page.</summary>
        public void Open(IMenuPage root)
        {
            CloseAll();
            Input.Enable();
            Push(root);
        }

        /// <summary>Opens <paramref name="page"/> over the current one.</summary>
        public void Push(IMenuPage page)
        {
            Current?.Exit();
            _pages.Push(page);
            page.Enter(this);
        }

        /// <summary>Opens <paramref name="page"/> instead of the current one, which does not come back.</summary>
        public void Replace(IMenuPage page)
        {
            if (_pages.Count > 0) _pages.Pop().Exit();
            _pages.Push(page);
            page.Enter(this);
        }

        /// <summary>Closes the current page; the one under it comes back, or the host closes when none is left.</summary>
        public void Pop()
        {
            if (_pages.Count == 0) return;
            _pages.Pop().Exit();
            if (_pages.Count > 0) Current.Enter(this);
            else Finish();
        }

        /// <summary>Closes every page.</summary>
        public void CloseAll()
        {
            if (_pages.Count == 0) return;
            while (_pages.Count > 0) _pages.Pop().Exit();
            Finish();
        }

        private void Finish()
        {
            Input.Disable();
            if (_screen != null) _screen.Hide();
            Closed?.Invoke();
        }

        private void PlayMenuSound(bool confirm)
        {
            if (Current is IMenuSoundControl control && !control.PlaysMenuSounds) return;
            MenuSoundsConfig sounds = MenuSoundsConfig.Load();
            AudioClip clip = sounds == null ? null : confirm ? sounds.UiConfirm : sounds.UiMove;
            if (clip == null) return;
            if (_ui == null)
            {
                _ui = gameObject.AddComponent<AudioSource>();
                _ui.playOnAwake = false;
                _ui.spatialBlend = 0f;
                _ui.ignoreListenerPause = true; // the menu is heard while the game is paused
                _ui.outputAudioMixerGroup = AudioRoutes.Master;
            }
            _ui.PlayOneShot(clip);
        }

        /// <summary>Esc (the input calls it; tests call it directly).</summary>
        public void OnBack()
        {
            if (_pages.Count > 1) LastBackFrame = Time.frameCount;
            Current?.Back();
        }

        private void Update() => Current?.Tick(Time.unscaledDeltaTime);
    }
}
