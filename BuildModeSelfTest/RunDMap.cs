// Run D's short launch with Map Editor only (Only = rundmap): a world with parts loads, they stand there, no error in the
// log. Build Mode isn't installed here, so nothing on this path may name a type of it (RunaSection does).
using System.Collections;
using ModdingToolkit.Testing;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private IEnumerator RunDMap()
        {
            if (!Auto.Value) { Info("[rund] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("rundmap")) yield break;
            RundMods("rundmap", false, true);
            using (var log = new LogCapture(true))
            {
                yield return RunaStart(false);
                if (_store == null || !_runaArmed || _catStop != null) { Check("rundmap: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
                _rundDone = false;
                yield return RundLoadWorld5("rundmap");
                Check("rundmap: World 5's parts load and stand", _rundDone, _catStop ?? "");
                yield return Wait(5f);
                RundErrors("rundmap", log);
            }
            var tried = RuncOtherAchievements();
            Check("rundmap: no achievement was tried but the known one at a world unload", tried.Length == 0, tried);
            CatUnchanged("rundmap");
            Check("rundmap: player 1's saved values never changed", _catStop == null, _catStop ?? "");
            Info("[rund] map reached its end");
        }
    }
}
