// Run D, section 1: World 5's records in the test world. The building and its free edges are
// counted, a wall goes into the west side and a tile beside it, both by hand, and undo twice gives the old bytes. The
// slots the hand is aimed at are worked out here from the file's records, apart from the mod's own map of them.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>The slots and buildings of what the world's file says is there now.</summary>
        private HouseMap RundMap()
        {
            _store.Flush();
            return HouseMap.Build(RunaRecords().Where(r => !r.Deleted && r.Pos != null && r.Rot != null)
                .Select(r => new PartIn { Id = r.Id, Key = r.Key, With = r.With, Pos = r.Pos, Rot = r.Rot, Size = r.Kind == MapItem.Shape ? r.Size : null })
                .ToList());
        }

        private IEnumerator RundWorld5()
        {
            yield return RundLoadWorld5("rund 1");
            if (!_rundDone) yield break;
            _rundDone = false;
            var floor = RundFloor();
            var middle = RundPoint(floor.Pos);
            var at = new Outcome();
            yield return OverField(OnGround(middle + new Vector3(0f, 0f, -12f)), at);
            if (!at.Ok) yield break;
            BuildMode.NoAgain = true;   // the section's end puts it back
            var p = Player(0);

            var map = RundMap();
            int things = map.Building(floor.Id).Count;
            Check("rund 1: 15 things are in the building", things == 15, $"{things}");
            var free = map.For("wall").Where(s => s.Kind == SlotKind.Edge && s.Taken == null && s.Why == null).ToList();
            Check("rund 1: the house has 6 free edges", free.Count == 6, $"{free.Count}: {string.Join(" ", free.Select(s => RundPoint(s.Pos).ToString("F1")).ToArray())}");
            // The two in the outer wall are about 4 m from the middle, the four inside about 2.
            var outer = free.Where(s => Flat2(RundPoint(s.Pos), middle) > 3f).OrderBy(s => s.Pos[0]).ToList();
            Check("rund 1: two of them are in the west side", outer.Count == 2 && outer.All(s => s.Pos[0] < middle.x),
                $"{outer.Count} outer, x {string.Join(" ", outer.Select(s => (s.Pos[0] - middle.x).ToString("F1")).ToArray())} from the middle");
            if (outer.Count == 0) yield break;

            var wall = new List<string>();
            yield return RundPut(p, "wall", outer[0], middle, wall, "rund 1, the west side");
            if (wall.Count == 0) yield break;
            var beside = RundPoint(outer[0].Pos);
            var tiles = RundMap().For("floor")
                .Where(s => s.Kind == SlotKind.Foundation && s.Taken == null && s.Why == null)
                .OrderBy(s => Vector3.Distance(RundPoint(s.Pos), beside)).ToList();
            if (tiles.Count == 0) { Check("rund 1: a tile has a place beside the new wall", false); yield break; }
            var tile = new List<string>();
            yield return RundPut(p, "floor", tiles[0], middle, tile, "rund 1, beside it");
            if (tile.Count == 0) yield break;

            for (int i = 1; i <= 2; i++)
            {
                var done = new Outcome();
                yield return RunaStep(p, true, done);
                Check($"rund 1: undo {i} is taken", done.Ok, done.Detail);
                yield return Wait(2f);
            }
            var bytes = RundBytes();
            Check("rund 1: after undo twice the file has World 5's bytes again", bytes.SequenceEqual(_rundWorld5), $"{bytes.Length} against {_rundWorld5.Length}");
            _rundDone = true;
        }
    }
}
