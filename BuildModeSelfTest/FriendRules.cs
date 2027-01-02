// The other PC as the shared round's rows see it: one order, its answer lines, and what they mean. No game, Unity or
// toolkit types, so it is tested offline with a made-up friend (tests/RoundTests).
//
// The friend is an object of the driving test's, found by name: each test DLL would have its
// own interface type of the same name.
//   IEnumerator Do(string order, Outcome o)                      o.Ok, o.Detail
//   IEnumerator DoFor(string order, double seconds, Outcome o)   for orders that watch for a while
//   string Answer                                                the last order's lines, joined with '\n'
//   bool Here                                                    in the world and answering
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace BuildModeSelfTest
{
    internal sealed class FriendReply
    {
        internal bool Ok;
        /// <summary>Why there is no answer to use.</summary>
        internal string Why;
        internal List<string> Lines = new List<string>();

        internal string Text => string.Join(" | ", Lines.Take(6).ToArray());
    }

    internal interface IFriend
    {
        IEnumerator Do(string order, FriendReply reply, double seconds = 30);
        string Answer { get; }
        bool Here { get; }
    }

    /// <summary><see cref="IFriend"/> over the driving test's object. Never waits longer than the order's time and 10 s.</summary>
    internal sealed class FriendOver : IFriend
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly object friend;
        private readonly Func<float> clock;

        internal FriendOver(object friend, Func<float> clock)
        {
            this.friend = friend;
            this.clock = clock;
        }

        public string Answer => Member(friend, "Answer") as string ?? "";

        public bool Here => Member(friend, "Here") is bool here && here;

        public IEnumerator Do(string order, FriendReply reply, double seconds = 30)
        {
            reply.Ok = false;
            reply.Lines = new List<string>();
            reply.Why = null;
            if (friend == null) { reply.Why = "there is no friend in this run"; yield break; }
            object outcome = null;
            IEnumerator body = null;
            try
            {
                if (!Here) reply.Why = "the friend isn't in the game";
                else body = Call(order, seconds, out outcome);
            }
            catch (Exception e) { reply.Why = $"'{order}' threw: {(e.InnerException ?? e).Message}"; }
            if (body == null)
            {
                reply.Why = reply.Why ?? $"the friend can't be given '{order}'";
                yield break;
            }

            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            float from = clock();
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                bool more;
                try { more = top.MoveNext(); }
                catch (Exception e) { reply.Why = $"'{order}' threw: {e.Message}"; yield break; }
                if (!more) { stack.Pop(); continue; }
                if (clock() - from > seconds + 10)
                {
                    reply.Why = $"the friend did not answer '{order}' within {(int)seconds} s";
                    yield break;
                }
                if (top.Current is IEnumerator nested) stack.Push(nested);
                else yield return top.Current;
            }

            if (!(Member(outcome, "Ok") is bool ok && ok))
            {
                reply.Why = $"the friend's answer to '{order}': {Member(outcome, "Detail") as string ?? "failed"}";
                yield break;
            }
            reply.Lines = Answer.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
            reply.Ok = true;
        }

        private IEnumerator Call(string order, double seconds, out object outcome)
        {
            outcome = null;
            bool timed = seconds > 30;
            var method = friend.GetType().GetMethods(Any).FirstOrDefault(m => m.Name == (timed ? "DoFor" : "Do")
                && m.GetParameters().Length == (timed ? 3 : 2));
            if (method == null) return null;
            outcome = Activator.CreateInstance(method.GetParameters().Last().ParameterType, true);
            var arguments = timed ? new[] { order, seconds, outcome } : new[] { order, outcome };
            return method.Invoke(friend, arguments) as IEnumerator;
        }

        private static object Member(object of, string name)
        {
            if (of == null) return null;
            var type = of.GetType();
            var property = type.GetProperty(name, Any);
            return property != null ? property.GetValue(of, null) : type.GetField(name, Any)?.GetValue(of);
        }
    }

    /// <summary>A thing in a list of what stands somewhere, the same on both PCs.</summary>
    internal sealed class Seen
    {
        internal string Name;
        internal float X, Y, Z;
        internal bool Drawn;

        internal float From(float x, float y, float z) =>
            (float)Math.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y) + (Z - z) * (Z - z));

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}@{1:F1},{2:F1},{3:F1}", Name, X, Y, Z);
    }

    internal static class FriendRules
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static float Number(string text) => float.Parse(text, NumberStyles.Float, Inv);

        /// <summary>"n=K", then K lines "Name pos=x,y,z drawn=a/b ...". Null when it isn't that.</summary>
        internal static List<Seen> List(IList<string> lines)
        {
            if (lines == null || lines.Count == 0 || !lines[0].StartsWith("n=", StringComparison.Ordinal)
                || !int.TryParse(lines[0].Substring(2), out int n) || lines.Count != n + 1) return null;
            var found = new List<Seen>();
            foreach (var line in lines.Skip(1))
            {
                var m = Regex.Match(line, @"^(\S+) pos=([-\d.]+),([-\d.]+),([-\d.]+) .*?drawn=(\d+)/\d+");
                if (!m.Success) return null;
                found.Add(new Seen
                {
                    Name = m.Groups[1].Value, X = Number(m.Groups[2].Value), Y = Number(m.Groups[3].Value),
                    Z = Number(m.Groups[4].Value), Drawn = m.Groups[5].Value != "0",
                });
            }
            return found;
        }

        /// <summary>"feet pos=x,y,z floor=y|none". Null when it isn't that.</summary>
        internal static (float X, float Y, float Z, float? Floor)? Feet(IList<string> lines)
        {
            var m = Regex.Match(lines?.FirstOrDefault() ?? "", @"^feet pos=([-\d.]+),([-\d.]+),([-\d.]+) floor=([-\d.]+|none)$");
            if (!m.Success) return null;
            return (Number(m.Groups[1].Value), Number(m.Groups[2].Value), Number(m.Groups[3].Value),
                m.Groups[4].Value == "none" ? (float?)null : Number(m.Groups[4].Value));
        }

        /// <summary>"frames n=K worst_ms=W". Null when it isn't that.</summary>
        internal static (int Frames, float Worst)? Frames(IList<string> lines)
        {
            var m = Regex.Match(lines?.FirstOrDefault() ?? "", @"^frames n=(\d+) worst_ms=([\d.]+)$");
            if (!m.Success) return null;
            return (int.Parse(m.Groups[1].Value, Inv), Number(m.Groups[2].Value));
        }

        /// <summary>The drawn things within <paramref name="metres"/> of a place.</summary>
        internal static int At(IEnumerable<Seen> list, float x, float y, float z, float metres) =>
            list.Count(s => s.Drawn && s.From(x, y, z) <= metres);

        /// <summary>
        /// What one list has and the other doesn't, by name and place, each thing matched once; null when they agree.
        /// Only drawn things count.
        /// </summary>
        internal static string Differ(IEnumerable<Seen> host, IEnumerable<Seen> friend, float metres)
        {
            var left = friend.Where(s => s.Drawn).ToList();
            var missing = new List<Seen>();
            foreach (var one in host.Where(s => s.Drawn))
            {
                var match = left.Where(s => s.Name == one.Name && s.From(one.X, one.Y, one.Z) <= metres)
                    .OrderBy(s => s.From(one.X, one.Y, one.Z)).FirstOrDefault();
                if (match == null) missing.Add(one);
                else left.Remove(match);
            }
            if (missing.Count == 0 && left.Count == 0) return null;
            return $"{missing.Count} only on the host: {Some(missing)}; {left.Count} only on the friend's PC: {Some(left)}";
        }

        private static string Some(List<Seen> list) => string.Join(" ", list.Take(4).Select(s => s.ToString()).ToArray());

        /// <summary>The places of a file that nothing drawn stands at (each thing of the list used once).</summary>
        internal static int NotThere(IEnumerable<float[]> places, IEnumerable<Seen> list, float metres)
        {
            var left = list.Where(s => s.Drawn).ToList();
            int missing = 0;
            foreach (var p in places)
            {
                var match = left.Where(s => s.From(p[0], p[1], p[2]) <= metres).OrderBy(s => s.From(p[0], p[1], p[2])).FirstOrDefault();
                if (match == null) missing++;
                else left.Remove(match);
            }
            return missing;
        }

        private static readonly Regex Place = new Regex(@"(""(?:pos|at)""\s*:\s*\[)\s*([-\d.eE+]+)\s*,\s*([-\d.eE+]+)\s*,\s*([-\d.eE+]+)\s*\]");

        /// <summary>A map file's text for another world, every place moved: the round's lawn maps on the island.</summary>
        internal static string Moved(string map, string world, float x, float y, float z, string title)
        {
            var text = Regex.Replace(map, @"(""world""\s*:\s*"")[a-z]+("")", "${1}" + world + "${2}");
            text = Regex.Replace(text, @"(""title""\s*:\s*"")[^""]*("")", "${1}" + title + "${2}");
            return Place.Replace(text, m => m.Groups[1].Value + string.Format(Inv, "{0}, {1}, {2}]",
                Number(m.Groups[2].Value) + x, Number(m.Groups[3].Value) + y, Number(m.Groups[4].Value) + z));
        }
    }
}
