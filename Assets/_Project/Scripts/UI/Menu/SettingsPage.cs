using System;
using Sightless.Settings;

namespace Sightless.UI.Menu
{
    /// <summary>
    /// The Settings page (DEV-11): five volume bars, screen shake, text speed, swapped channels, and the way into the
    /// calibration. Draws <see cref="SettingsPageModel"/> on the host's screen. The pause menu opens it now; the main menu (DEV-17)
    /// can open the same page from its own <see cref="MenuHost"/>.
    /// </summary>
    public sealed class SettingsPage : IMenuPage
    {
        private readonly SettingsPageModel _model;
        private readonly Func<IMenuPage> _calibration;
        private MenuHost _host;

        /// <summary>Creates the page. <paramref name="calibration"/> makes the page the Calibrate row opens (null = the row does nothing).</summary>
        public SettingsPage(GameSettings settings, Func<IMenuPage> calibration = null)
        {
            _model = new SettingsPageModel(settings);
            _calibration = calibration;
        }

        /// <summary>The state of the page.</summary>
        public SettingsPageModel Model => _model;

        /// <inheritdoc />
        public void Enter(MenuHost host)
        {
            _host = host;
            Redraw();
        }

        /// <inheritdoc />
        public void Move(int x, int y)
        {
            if (y != 0) _model.Move(y);
            if (x != 0) _model.Change(x);
            Redraw();
        }

        /// <inheritdoc />
        public void Confirm()
        {
            switch (_model.Confirm())
            {
                case SettingsAction.OpenCalibration:
                {
                    IMenuPage page = _calibration?.Invoke();
                    if (page != null) _host.Push(page);
                    break;
                }
                case SettingsAction.Back:
                    _host.Pop();
                    return;
            }
            Redraw();
        }

        /// <inheritdoc />
        public void Back() => _host.Pop();

        /// <inheritdoc />
        public void Tick(float unscaledDeltaTime) { }

        /// <inheritdoc />
        public void Exit() { }

        private void Redraw() => _host.Screen.Show("Settings", null, _model.Lines(),
            "W/S choose    A/D change    E confirm    Esc back");
    }
}
