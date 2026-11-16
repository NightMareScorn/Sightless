using System.Collections.Generic;
using NUnit.Framework;
using Sightless.CameraRig;
using UnityEngine;

namespace Sightless.Tests.CameraRig
{
    /// <summary>GDD 2.10: the camera belongs to the room that contains the Disciple.</summary>
    public class CameraRoomSelectorTests
    {
        private static readonly Rect ROOM_A = Rect.MinMaxRect(-2f, -4f, 49f, 16f);
        private static readonly Rect ROOM_B = Rect.MinMaxRect(49f, -6f, 95f, 16f);
        private static readonly List<Rect> ROOMS = new List<Rect> { ROOM_A, ROOM_B };

        [Test]
        public void PointInRoomB_SelectsB()
        {
            Assert.AreEqual(1, CameraRoomSelector.Select(ROOMS, 0, new Vector2(60f, 0f)));
        }

        [Test]
        public void PointStillInsideCurrentRoom_KeepsIt_EvenWhereRoomsOverlap()
        {
            var overlapping = new List<Rect> { Rect.MinMaxRect(0f, 0f, 10f, 10f), Rect.MinMaxRect(8f, 0f, 20f, 10f) };

            Assert.AreEqual(0, CameraRoomSelector.Select(overlapping, 0, new Vector2(9f, 1f)));
            Assert.AreEqual(1, CameraRoomSelector.Select(overlapping, 1, new Vector2(9f, 1f)));
        }

        [Test]
        public void PointOutsideEveryRoom_KeepsCurrentRoom()
        {
            Assert.AreEqual(1, CameraRoomSelector.Select(ROOMS, 1, new Vector2(200f, 0f)));
        }

        [Test]
        public void NoCurrentRoom_PicksTheContainingOne()
        {
            Assert.AreEqual(0, CameraRoomSelector.Select(ROOMS, -1, new Vector2(3f, 0f)));
        }
    }
}
