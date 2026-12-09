using NUnit.Framework;
using Sightless.Audio;
using UnityEditor;
using UnityEngine;

namespace Sightless.Tests.Combat
{
    /// <summary>DEV-08 spec C: the player sounds config carries the five placeholder clips, and the heartbeat is low.</summary>
    public class PlayerSoundsAssetTests
    {
        private const string PATH = "Assets/_Project/Data/Config/PlayerSoundsConfig.asset";

        [Test]
        public void PlayerSoundsConfig_HasTheFivePlaceholders()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<PlayerSoundsConfig>(PATH);
            Assert.IsNotNull(cfg, PATH);

            AssertClip(cfg.TeaDrinkClip, "sfx_player_tea_drink_ph");
            AssertClip(cfg.FlaskEmptyClip, "sfx_player_flask_empty_ph");
            AssertClip(cfg.TeaDeniedClip, "sfx_player_tea_denied_ph");
            AssertClip(cfg.DeathClip, "sfx_player_death_ph");
            AssertClip(cfg.HeartbeatClip, "sfx_hud_heartbeat_ph");
        }

        [Test]
        public void Heartbeat_IsQuieterThanThePlayersOtherSounds()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<PlayerSoundsConfig>(PATH);

            Assert.Less(cfg.HeartbeatVolumeDb, cfg.TeaDrinkVolumeDb);
            Assert.AreEqual(0.8f, cfg.HeartbeatIntervalSeconds, 1e-4f);
        }

        private static void AssertClip(AudioClip clip, string name)
        {
            Assert.IsNotNull(clip, name);
            Assert.AreEqual(name, clip.name);
        }
    }
}
