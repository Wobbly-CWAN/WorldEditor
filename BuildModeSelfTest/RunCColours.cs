// Run C, section 12 (only when named, s:12): the mod's colour window opens with its cursor on the first swatch, then
// Run B2's two colour sections that failed, the toolkit's "colour" and "colours".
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
        private IEnumerator RuncColours()
        {
            var at = new Outcome();
            yield return RuncClear();
            if (_catStop != null) yield break;
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var chairs = new List<ModWorldObject>();
            yield return RunbPut(RunbChair(), _field + new Vector3(0f, 0f, 6f), chairs);
            var chair = chairs[0];
            if (chair == null) { Check("runc colours: a chair", false); yield break; }
            yield return LookAt(p, Box(chair.GameObject).center);
            yield return RunbWindow(p, chair, at);
            if (!at.Ok) yield break;
            yield return Shot("runc-colour-first");
            // The keys press what the cursor is on: nothing has moved it.
            KitProbe.FeedKeys("", KeyCode.Return);
            yield return Frames(8);
            Check("runc colours: the colour window opens on swatch 1", RunbColour(chair) == Colours.Swatches[0],
                $"A at once gives {RunbColour(chair)}, swatch 1 is {Colours.Swatches[0]}");
            KitProbe.Window(p)?.Close();
            yield return Frames(5);

            // As Run B2 had it: nobody flying.
            yield return RuncClear();
            if (_catStop != null) yield break;
            yield return RunaToolkit("ColourChecks");
            KitProbe.Window(p)?.Close();
            yield return DropJoinedPlayers();
            yield return RuncClear();
            if (_catStop != null) yield break;
            _runbWheelSeconds = 15f;
            yield return RunbColours();
            _runbWheelSeconds = 60f;
            RuncSafe("B2's colours");
            _runcDone = true;
        }
    }
}
