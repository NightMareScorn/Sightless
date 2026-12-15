using NUnit.Framework;
using Sightless.World;

namespace Sightless.Tests.World
{
    /// <summary>DEV-14 spec B, Q9 (GDD 5.3): the teleport menu lists touched Shrines in map order and opens on "(here)".</summary>
    public class ShrineMenuModelTests
    {
        private static readonly ShrineMenuEntry ASH = new ShrineMenuEntry("ash", "Ash Shrine", 0);
        private static readonly ShrineMenuEntry COURTYARD = new ShrineMenuEntry("courtyard", "Courtyard Shrine", 1);
        private static readonly ShrineMenuEntry GATE = new ShrineMenuEntry("gate", "Gate Shrine", 2);

        [Test]
        public void Open_ListsInMapOrder_AndSelectsHere()
        {
            var m = new ShrineMenuModel();

            m.Open(new[] { GATE, ASH, COURTYARD }, "courtyard");

            Assert.AreEqual("ash", m.Entries[0].Id);
            Assert.AreEqual("courtyard", m.Entries[1].Id);
            Assert.AreEqual("gate", m.Entries[2].Id);
            Assert.AreEqual(1, m.Selected);
            Assert.AreEqual("Courtyard Shrine (here)", m.Label(1));
            Assert.AreEqual("Ash Shrine", m.Label(0));
        }

        [Test]
        public void Move_StopsAtTheEnds_WithoutWrapping()
        {
            var m = new ShrineMenuModel();
            m.Open(new[] { ASH, COURTYARD, GATE }, "ash");

            m.Move(-1);
            Assert.AreEqual(0, m.Selected, "no wrap at the top");
            m.Move(1);
            m.Move(1);
            m.Move(1);
            Assert.AreEqual(2, m.Selected, "no wrap at the bottom");
        }

        [Test]
        public void ConfirmingHere_Closes()
        {
            var m = new ShrineMenuModel();
            m.Open(new[] { ASH, COURTYARD }, "ash");

            Assert.AreEqual(ShrineMenuAction.Close, m.Confirm(out _));
            Assert.IsFalse(m.IsOpen);
        }

        [Test]
        public void ConfirmingAnother_TeleportsThere()
        {
            var m = new ShrineMenuModel();
            m.Open(new[] { ASH, COURTYARD }, "ash");
            m.Move(1);

            Assert.AreEqual(ShrineMenuAction.Teleport, m.Confirm(out string id));
            Assert.AreEqual("courtyard", id);
        }

        [Test]
        public void OnlyTheAshShrine_ListsOneLine()
        {
            var m = new ShrineMenuModel();

            m.Open(new[] { ASH }, "ash");

            Assert.AreEqual(1, m.Entries.Count);
            Assert.AreEqual("Ash Shrine (here)", m.Label(0));
        }

        [Test]
        public void Close_ClosesWithoutChoosing()
        {
            var m = new ShrineMenuModel();
            m.Open(new[] { ASH }, "ash");

            m.Close();

            Assert.IsFalse(m.IsOpen);
            Assert.IsNull(m.SelectedId);
        }
    }
}
