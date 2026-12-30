using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [UnityTest]
        public IEnumerator CargoChecksSlotAndTurnsBeforeLocking()
        {
            yield return LoadSurface("AcidSprings");
            var player = SurfacePlayer();
            HoldPlayer(player);
            ((Behaviour)player).enabled = false;
            var station = (Component)Object.FindAnyObjectByType(GameplayType("StorageMinigame"));
            var manager = (Component)ReadMember(station, "minigameManager");
            Call(station, "SetPaused", false);
            Call(station, "TriggerObjectiveStart");
            Call(manager, "StartMinigame", station);
            yield return null;
            yield return null;
            var root = (GameObject)ReadMember(station, "plane");
            var grid = root.GetComponentInChildren(GameplayType("GridManager"));
            var samples = ((System.Array)ReadMember(grid, "pieces")).Cast<Component>().ToArray();
            var turn = root.GetComponentsInChildren<UnityEngine.UI.Button>().Single(k => k.name == "Turn sample");
            var piece = samples[0];
            var origin = (Vector2Int)ReadMember(piece, "CorrectPosition");
            Assert.IsTrue((bool)Call(grid, "CanPlacePiece", piece, Vector2Int.zero), "A free orientation must fit.");
            Assert.IsFalse((bool)Call(grid, "TryPlacePiece", piece, new Vector2Int(3,3)), "Extending outside the case must fail");
            Call(grid, "Select", piece);
            ClickInstrumentKey(turn, Camera.main);
            Assert.IsTrue((bool)ReadMember(piece, "Aligned"));
            Assert.IsTrue((bool)Call(grid, "TryPlacePiece", piece, origin + Vector2Int.right), "Any clear slot must work");
            Assert.IsFalse((bool)Call(grid, "CanPlacePiece", samples[2], origin + Vector2Int.right), "Overlap must fail");
            Call(grid, "ResetPieces");
            Call(grid, "TurnPiece", piece);
            Assert.IsTrue((bool)Call(grid, "TryPlacePiece", piece, origin));
            int Guides() => root.GetComponentsInChildren<UnityEngine.UI.Image>().Count(image => image.name == "Slot guide");
            Assert.AreEqual(12,Guides(),"Only unoccupied slots should show their guides.");
            Assert.IsFalse((bool)Call(grid, "TryPlacePiece", piece, origin), "Double drop");
            Call(grid,"Select",piece);
            Assert.IsTrue((bool)Call(grid,"TryPlacePiece",piece,origin+Vector2Int.right));
            Assert.IsTrue((bool)Call(grid,"CanPlacePiece",samples[2],origin));
            Assert.AreEqual(12,Guides());
            Call(grid, "ResetPieces");
            Assert.AreEqual(16,Guides(),"Reset restores all slot markers.");
            Assert.IsFalse((bool)ReadMember(piece, "isPlaced"));
            Assert.AreEqual(0, ReadMember(piece, "QuarterTurns"));
            Object.Destroy(CaptureGameplay("Cargo-slots"));
            var line = samples[3];
            Call(grid, "Select", line);
            ClickInstrumentKey(turn, Camera.main);
            yield return null;
            Object.Destroy(CaptureGameplay("Cargo-turned"));
            var handle = line.transform.Find("PieceCell");
            var pointer = InstrumentPointer(Camera.main, handle.position);
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            pointer.pointerPressRaycast = hits.First(hit => hit.gameObject == handle.gameObject);
            var handler = ExecuteEvents.GetEventHandler<IDragHandler>(handle.gameObject);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.beginDragHandler);
            var target = (Vector3)grid.GetType().GetMethod("GetCellWorldPosition",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(grid, new[] { ReadMember(line, "CorrectPosition") });
            pointer.position = Camera.main.WorldToScreenPoint(target);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.endDragHandler);
            Assert.IsTrue((bool)ReadMember(line, "isPlaced"), "Turned sample can be dragged into place");
            foreach (var sample in samples)
            {
                if (sample == line) continue;
                Assert.IsFalse((bool)ReadMember(station, "IsComplete"));
                int turns = (int)ReadMember(sample, "CorrectQuarterTurns");
                for (int i = 0; i < turns; i++) Call(grid, "TurnPiece", sample);
                Assert.IsTrue((bool)Call(grid, "TryPlacePiece", sample, ReadMember(sample, "CorrectPosition")), sample.name);
            }
            Assert.AreEqual(16, ((System.Array)ReadMember(grid, "occupiedCells")).Cast<Component>().Count(c => c));
            Assert.AreEqual(0,Guides(),"No guides behind stored samples.");
            Assert.IsTrue((bool)ReadMember(station, "IsComplete"));
            yield return new WaitForSecondsRealtime(.45f);
            Object.Destroy(CaptureGameplay("Cargo-secured"));
            Call(manager, "EndCurrentMinigame");
        }
    }
}
