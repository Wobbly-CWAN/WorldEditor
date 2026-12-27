// Run D, section 1 and the World 5 load that it shares with the Map Editor's launch.
// RundLoadWorld5 is on that path too: nothing of Build Mode in it.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using MapOverlay;
using ModdingToolkit.Testing;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string RundWorld5Md5 = "a7b2390b92eda815dcfbdcb7ba551b91";

        private byte[] _rundWorld5;
        private List<MapItem> _rundTheirs;

        /// <summary>
        /// the player's World 5 file becomes this world's file, as a whole, and its shapes are built round the player.
        /// Sets <see cref="_rundDone"/> when the file kept its bytes and every shape stands.
        /// </summary>
        private IEnumerator RundLoadWorld5(string tag)
        {
            _rundWorld5 = null;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BuildModeSelfTest.world5.wobblymap"))
            using (var copy = new MemoryStream())
            {
                if (stream != null)
                {
                    stream.CopyTo(copy);
                    _rundWorld5 = copy.ToArray();
                }
            }
            if (_rundWorld5 == null) { Check($"{tag}: World 5's file is in this build", false); yield break; }
            string md5;
            using (var hash = MD5.Create()) md5 = string.Concat(hash.ComputeHash(_rundWorld5).Select(b => b.ToString("x2")).ToArray());
            Check($"{tag}: it is the World 5 file the numbers were counted in", md5 == RundWorld5Md5, md5);
            var text = Encoding.UTF8.GetString(_rundWorld5);
            _rundTheirs = MapFile.Parse(text).Items.ToList();
            var shapes = _rundTheirs.Where(r => r.Kind == MapItem.Shape).ToList();
            var floor = RundFloor();
            if (floor == null) { Check($"{tag}: World 5 has a floor", false); yield break; }
            var house = RundPoint(floor.Pos);
            var reached = new Outcome();
            yield return Travel(house.x, house.z - 12f, () => Ground(house.x, house.z - 12f), reached);
            if (!reached.Ok) { Check($"{tag}: World 5's house is reached", false, reached.Detail); yield break; }
            Check($"{tag}: World 5's file is written", UseFile(text));
            var built = RunaBuilt();
            yield return RunaWait(() => shapes.All(r => built.Has(r.Id)), 60f, "World 5's shapes to be built");
            yield return Wait(10f);   // whatever would rewrite the file has had its time
            bool stand = shapes.Count > 0 && shapes.All(r => built.Has(r.Id));
            Check($"{tag}: all of World 5's shapes stand", stand, $"{shapes.Count(r => built.Has(r.Id))} of {shapes.Count}");
            bool same = RundBytes().SequenceEqual(_rundWorld5);
            Check($"{tag}: the file has the same bytes after the load", same, $"{RundBytes().Length} against {_rundWorld5.Length}");
            _rundDone = stand && same && md5 == RundWorld5Md5;
        }

        /// <summary>The largest floor of the file: the house's.</summary>
        private MapItem RundFloor() => _rundTheirs.Where(r => r.Kind == MapItem.Shape && r.Key == "floor")
            .OrderByDescending(r => r.Size[0] * r.Size[2]).ThenBy(r => r.Id, System.StringComparer.Ordinal).FirstOrDefault();
    }
}
