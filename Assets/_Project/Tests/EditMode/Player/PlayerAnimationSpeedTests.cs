using NUnit.Framework;
using Sightless.Player;
using UnityEngine;

namespace Sightless.Tests.Player
{
    /// <summary>
    /// ART-05 playtest: while a scripted walk moves the frozen Disciple (Prologue: led into the hall, rushing to the Elder),
    /// its own velocity is 0; the animation shows the walk's speed instead, so it runs rather than sliding.
    /// </summary>
    public class PlayerAnimationSpeedTests
    {
        [Test]
        public void ScriptedWalk_ShowsTheWalkSpeed()
        {
            Assert.AreEqual(3f, PlayerAnimationDriver.AnimationSpeedX(Vector2.zero, 3f));
        }

        [Test]
        public void NoScriptedWalk_ShowsTheMotorSpeed()
        {
            Assert.AreEqual(4.5f, PlayerAnimationDriver.AnimationSpeedX(new Vector2(-4.5f, 1f), 0f));
        }
    }
}
