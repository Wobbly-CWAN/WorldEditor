// Runs the shared round's rows: each row by itself with its own time limit, the game tidied
// after it, START and DONE around it. The same file, byte for byte, in both test projects. No game, Unity or toolkit types,
// so it is tested offline (tests/RoundTests).
//
// A host is a self-test plugin that has rows. Everything on it is found by name and may be missing:
//   IEnumerator Row_M14(Outcome o)   a row (the parameter's type is made with its parameterless constructor)
//   void RoundPrepare()              before the first row
//   string RoundTake(string folder)  the test's maps folder; null: taken, else why not
//   IEnumerator RoundTidy()          puts the game back after a row
//   void RoundRestore()              after the last row
//   string RoundEnds()               after a row; not null: no further row runs, for this reason
//   object RoundFriend               the vanilla friend; the first one found is handed to the others
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Round
{
    internal sealed class RoundDriver
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal Func<float> Clock;
        internal Action<string> Info;
        internal Action<string, bool, string> Check;
        internal Action<string, string> Skip;
        /// <summary>Why the game isn't clean, or null.</summary>
        internal Func<string> Unclean = () => null;
        /// <summary>To the main menu and into the world again.</summary>
        internal Func<IEnumerator> Reload;
        /// <summary>Ahead of a row's START. why[0]: the row is NOT RUN for this reason. why[1]: the run ends here.</summary>
        internal Func<RoundRow, string[], IEnumerator> Before;
        internal float CleanWait = 30f, StepLimit = 90f, ReloadLimit = 400f;
        internal Func<RoundRow, float> Limit = row => row.Seconds * 2f + 60f;

        private readonly IList<object> hosts;

        internal RoundDriver(IList<object> hosts) => this.hosts = hosts;

        internal IEnumerator Run(IList<RoundRow> rows, string mapsFolder)
        {
            try
            {
                foreach (var host in hosts)
                    if (!Call(host, "RoundPrepare", out _)) yield break;
                foreach (var host in hosts)
                {
                    if (!Call(host, "RoundTake", out var why, mapsFolder)) yield break;
                    if (why == null) continue;
                    Check("round: the maps folder is the test's own, so rows run", false, (string)why);
                    yield break;
                }
                HandFriend();

                string blocked = null, blockedWhy = null;
                foreach (var row in rows)
                {
                    // A group that was given up ends with its world; the next one starts from the menu.
                    if (blocked != null && blocked != row.World)
                    {
                        blocked = null;
                        yield return Limited("round: reload before " + row.Id, Reload?.Invoke(), ReloadLimit);
                    }
                    // A row of a group that was given up isn't made ready: it doesn't run anyway.
                    if (blocked == null && Before != null)
                    {
                        var why = new string[2];
                        yield return Limited("before " + row.Id, Before(row, why), ReloadLimit * 2);
                        if (why[1] != null) break;
                        if (why[0] != null)
                        {
                            Info("NOT RUN " + row.Id + ": " + why[0]);
                            continue;
                        }
                    }
                    Info("START " + row.Id);
                    object on = null;
                    MethodInfo method = null;
                    foreach (var host in hosts)
                        if ((method = Find(host.GetType(), row.Method)) != null) { on = host; break; }
                    if (blocked != null) Info("NOT RUN " + row.Id + ": " + blockedWhy);
                    else if (method == null) Skip(row.Id, "not built");
                    else
                    {
                        var body = Body(row.Id, on, method);
                        if (body != null) yield return Limited(row.Id, body, Limit(row));
                    }
                    Info("DONE " + row.Id);
                    var ends = Ends();
                    if (ends != null)
                    {
                        Info("round: ends after " + row.Id + ": " + ends);
                        break;
                    }
                    if (blocked != null || method == null) continue;

                    var state = new string[1];
                    yield return Tidy(row.Id, state);
                    if (state[0] == null) continue;
                    Info("round: not clean after " + row.Id + " (" + state[0] + "), to the menu and in again");
                    yield return Limited(row.Id + ": reload", Reload?.Invoke(), ReloadLimit);
                    yield return Tidy(row.Id, state);
                    if (state[0] == null) continue;
                    Check(row.Id + ": the game is clean again afterwards", false, state[0]);
                    blocked = row.World;
                    blockedWhy = "the game isn't clean after " + row.Id + ": " + state[0];
                }
            }
            finally
            {
                foreach (var host in hosts) Call(host, "RoundRestore", out _);
            }
        }

        private string Ends()
        {
            foreach (var host in hosts)
                if (Call(host, "RoundEnds", out var why) && why != null) return (string)why;
            return null;
        }

        /// <summary>Every host tidies, then up to <see cref="CleanWait"/> seconds for the game to be clean.</summary>
        private IEnumerator Tidy(string id, string[] state)
        {
            foreach (var host in hosts)
            {
                if (!Call(host, "RoundTidy", out var tidy) || tidy == null) continue;
                yield return Limited(id + ": tidying", (IEnumerator)tidy, StepLimit);
            }
            float from = Clock();
            while (true)
            {
                try { state[0] = Unclean(); }
                catch (Exception e) { state[0] = "looking threw " + e.Message; }
                if (state[0] == null || Clock() - from >= CleanWait) yield break;
                yield return null;
            }
        }

        /// <summary>
        /// Runs a step and what it yields as one, until it ends, throws or passes its limit; either way the run goes on.
        /// What is left of it is disposed, innermost first, so its finally blocks run.
        /// </summary>
        internal IEnumerator Limited(string what, IEnumerator step, float limit)
        {
            if (step == null) yield break;
            var stack = new Stack<IEnumerator>();
            stack.Push(step);
            float from = Clock();
            try
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    bool more;
                    try { more = top.MoveNext(); }
                    catch (Exception e)
                    {
                        Check(what + ": runs without exceptions", false, e.ToString());
                        yield break;
                    }
                    if (!more)
                    {
                        Dispose(what, stack.Pop());
                        continue;
                    }
                    if (Clock() - from > limit)
                    {
                        Check(what + ": finishes within " + (int)limit + " s", false, "");
                        yield break;
                    }
                    if (top.Current is IEnumerator nested) stack.Push(nested);
                    else yield return top.Current;
                }
            }
            finally
            {
                while (stack.Count > 0) Dispose(what, stack.Pop());
            }
        }

        private void Dispose(string what, IEnumerator one)
        {
            try { (one as IDisposable)?.Dispose(); }
            catch (Exception e) { Check(what + ": cleans up without exceptions", false, e.ToString()); }
        }

        private IEnumerator Body(string id, object host, MethodInfo method)
        {
            try
            {
                var outcome = Activator.CreateInstance(method.GetParameters()[0].ParameterType, true);
                return (IEnumerator)method.Invoke(host, new[] { outcome });
            }
            catch (Exception e)
            {
                Check(id + ": the row can be started", false, e.ToString());
                return null;
            }
        }

        private static MethodInfo Find(Type type, string name)
        {
            // Private methods of a base class don't come with the derived type's.
            for (; type != null; type = type.BaseType)
            {
                var found = type.GetMethods(Any | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == 1 && typeof(IEnumerator).IsAssignableFrom(m.ReturnType));
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>False when the host has the method and it threw; a host without it is fine.</summary>
        private bool Call(object host, string name, out object result, params object[] arguments)
        {
            result = null;
            try
            {
                var method = host.GetType().GetMethod(name, Any);
                if (method != null) result = method.Invoke(host, arguments);
                return true;
            }
            catch (Exception e)
            {
                Check("round: " + name + " of " + host.GetType().Namespace + " runs", false, e.ToString());
                return false;
            }
        }

        private void HandFriend()
        {
            var friend = hosts.Select(h => h.GetType().GetProperty("RoundFriend", Any)?.GetValue(h, null)).FirstOrDefault(f => f != null);
            if (friend == null) return;
            foreach (var host in hosts)
            {
                var property = host.GetType().GetProperty("RoundFriend", Any);
                if (property != null && property.CanWrite && property.GetValue(host, null) == null) property.SetValue(host, friend, null);
            }
        }
    }
}
