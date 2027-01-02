// s:maploads' verdicts on the host where a check could pass without having seen anything. No game or Unity types:
// tests/BuildModeTests compiles this file too.
namespace BuildModeSelfTest
{
    /// <summary>Each method gives null for a pass, else what's wrong.</summary>
    internal static class MapLoadsRules
    {
        internal const string Word = "s:maploads", MarkersOnly = "s:maploads-markers", LoadsOnly = "s:maploads-loads";
        /// <summary>Only what an earlier run didn't measure: squares, cars into garage and fences, the garage door, far loads.</summary>
        internal const string Rest = "s:maploads-rest";

        internal static bool RunsRest(string[] words) => System.Array.IndexOf(words, Rest) >= 0;

        internal static bool Markers(string[] words) => System.Array.IndexOf(words, Word) >= 0 || System.Array.IndexOf(words, MarkersOnly) >= 0;

        internal static bool Loads(string[] words) => System.Array.IndexOf(words, Word) >= 0 || System.Array.IndexOf(words, LoadsOnly) >= 0;

        /// <summary>The loads start only on an empty stage with the friend in, with one player.</summary>
        internal static string Between(int ourThings, int markers, int friendPlayers) =>
            ourThings == 0 && markers == 0 && friendPlayers == 1 ? null : $"{ourThings} things, {markers} markers, friend's players {friendPlayers}";

        /// <summary>A thing is solid only once it's set down: one waiting for room is held, without colliders.</summary>
        internal static bool Stands(bool valid, bool held) => valid && !held;

        /// <summary>How far a piece is from where it was; -2 for one that turned (a tower can turn round its end).</summary>
        internal static float Moved(float distance, float degrees) => degrees < 1f ? distance : -2f;

        // Where the many things go: rows Apart from each other, the nearest first, none within KeepClear of a place in keep
        // (players stand there). The near field is a flat strip; `clear` leaves the middle to the pieces (row 8).
        internal const float Apart = 2.5f, KeepClear = 4.5f, NearWide = 20f, NearSouth = -60f, NearNorth = 75f, FarReach = 30f;
        /// <summary>Row 8's things beside the five pieces: 500 exist round the host at most.</summary>
        internal const int JoinMany = 480, Pieces = 5, AroundHost = 500;

        internal static (float X, float Z)[] Spots(bool far, bool clear, params (float X, float Z)[] keep)
        {
            float wide = far ? FarReach : NearWide, south = far ? -FarReach : NearSouth, north = far ? FarReach : NearNorth;
            var spots = new System.Collections.Generic.List<(float X, float Z)>();
            for (float x = -wide; x <= wide; x += Apart)
                for (float z = south; z <= north; z += Apart)
                {
                    if (clear && z >= -25f && z <= 35f) continue;
                    bool taken = false;
                    foreach (var k in keep)
                        if ((x - k.X) * (x - k.X) + (z - k.Z) * (z - k.Z) < KeepClear * KeepClear) taken = true;
                    if (!taken) spots.Add((x, z));
                }
            spots.Sort((a, b) =>
            {
                int by = (a.X * a.X + a.Z * a.Z).CompareTo(b.X * b.X + b.Z * b.Z);
                return by != 0 ? by : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z);
            });
            return spots.ToArray();
        }

        // Rows 7, 9 and the squares row: places whose terrain (test-maps/grid.npy) is flat within 0.1 m over 60 m, at least
        // 850 m from the field and 1000 m from the road. The game looks at what's built there; the first free one is used.
        // The low ground by the south-west town comes last: s:far met buildings all over it.
        internal static readonly (float X, float Z)[] FarSites =
        {
            (821f, 636f), (640f, 745f), (708f, 1019f), (-7f, -370f), (-36f, -233f), (-91f, -75f), (-226f, -288f), (-153f, -431f),
            (-271f, -429f), (-388f, -429f), (261f, -245f), (897f, 519f), (-757f, -772f), (-743f, -589f), (-507f, -771f),
            (-524f, -653f), (-407f, -546f), (-622f, -536f),
        };

        /// <summary>A car's speed is written as it is this far from the wall. Its middle stops up to 4.3 m short.</summary>
        internal const float SpeedAt = 6f;

        /// <summary>A car run counts when it still had this speed <see cref="SpeedAt"/> before the wall.</summary>
        internal static bool CarCounts(float atWall) => atWall >= 30f;

        internal const float ArriveReach = 5f, LoseWithin = 1f, Fast = 30f, Stopped = 5f;

        /// <summary>The first time a car came from above <see cref="Fast"/> to below <see cref="Stopped"/>: how long it took
        /// (In, -1 for never) and how far before the wall its middle then was (At).</summary>
        internal struct SpeedLoss
        {
            private float? _fast;
            private float? _in;
            internal float In => _in ?? -1f;
            internal float At { get; private set; }

            internal void See(float speed, float time, float short_)
            {
                if (_in != null) return;
                if (speed > Fast) _fast = time;
                else if (speed < Stopped && _fast != null) { _in = time - _fast.Value; At = short_; }
            }
        }

        /// <summary>A car got to the wall when its middle came within <see cref="ArriveReach"/> and it lost its speed
        /// there, within <see cref="LoseWithin"/> seconds.</summary>
        internal static string Arrived(float nearest, SpeedLoss loss)
        {
            if (nearest > ArriveReach) return $"never arrived: never came nearer than {nearest:F1} m";
            if (loss.In < 0f) return $"never arrived: never lost its speed (nearest {nearest:F1} m)";
            if (loss.In > LoseWithin || loss.At > ArriveReach) return $"never arrived: speed lost in {loss.In:F2} s at {loss.At:F1} m";
            return null;
        }

        /// <summary>How far out a car has been through, not only into: past a tower (4.5 m thick), in through the back of a
        /// garage, past a fence.</summary>
        internal static float ThroughAt(string wall, float face) => face + (wall == "tower" ? 5f : wall == "garage" ? 2f : 3f);

        /// <summary>Climbing was tried only when the hands took hold again and again.</summary>
        internal static string Gripped(int grips) => grips >= 3 ? null : $"not measured: grips={grips}";

        internal static string AllThere(int have, int wanted) =>
            wanted > 0 && have == wanted ? null : $"{have} of {wanted}";

        /// <summary>moved: how far each piece is from where it was, -1 for one that's gone.</summary>
        internal static string Still(float[] moved, int wanted)
        {
            if (wanted <= 0 || moved.Length != wanted) return $"{moved.Length} of {wanted} pieces looked at";
            foreach (float m in moved)
                if (m < 0f || m >= 0.05f) return $"a piece moved {m:F3} m";
            return null;
        }

        /// <summary>A run into a piece says something only when the car or player got to it.</summary>
        internal static string Reached(float nearest, float reach) => nearest <= reach ? null : $"never came nearer than {nearest:F1} m";

        /// <summary>The garage from its front: in past the door, never out of the back.</summary>
        internal static string Garage(float deepest, float front, float back)
        {
            if (deepest < front + 1f) return $"not measured: never got in ({deepest:F1}, front {front:F1})";
            return deepest <= back ? null : $"out of the back ({deepest:F1}, back {back:F1})";
        }
    }
}
