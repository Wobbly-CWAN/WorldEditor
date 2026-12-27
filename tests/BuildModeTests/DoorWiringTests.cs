using System;
using System.IO;
using System.Runtime.CompilerServices;
using Xunit;

/// <summary>What runs only in the game: picking up (what it reads before and after the hold), and the order of steps in the self-test.</summary>
public class DoorWiringTests
{
    private static string PickUp([CallerFilePath] string here = null)
    {
        string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildMode/BuildMode.cs"));
        int from = source.IndexOf("internal static void PickUp(", StringComparison.Ordinal);
        int to = source.IndexOf("private static void Carried(", from, StringComparison.Ordinal);
        return source.Substring(from, to - from);
    }

    // The toolkit takes a door that stands open into the hand shut: a turn read before the hold would be put down with it.
    [Fact]
    public void ADoorPickedUpOpenIsCarriedAsItIsInTheHand()
    {
        string body = PickUp();
        int held = body.IndexOf("o.Hold()", StringComparison.Ordinal);
        Assert.True(held > 0);
        int read = body.IndexOf("(position, rotation) = (t.position, t.rotation);", held, StringComparison.Ordinal);
        Assert.True(read > held, "the pose is read again after the hold");
        Assert.True(body.IndexOf("t = o.GameObject.transform;", held, StringComparison.Ordinal) is int t && t > held && t < read,
            "of the object there is after the hold");
        Assert.True(body.IndexOf("Overlay.Grabbing(o)", StringComparison.Ordinal) > read, "undo takes it shut too");
        Assert.True(body.IndexOf("Carried(s, o, position, rotation,", StringComparison.Ordinal) > read);
    }

    private static string SelfTest(string from, string to, [CallerFilePath] string here = null)
    {
        string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../BuildModeSelfTest/RunDSwitching6.cs"));
        int start = source.IndexOf(from, StringComparison.Ordinal);
        return source.Substring(start, source.IndexOf(to, start, StringComparison.Ordinal) - start);
    }

    // Discard leaves a thing with a record standing: the car put down in the doorway has to be deleted.
    [Fact]
    public void TheSelfTestTakesItsCarAwayBeforeTheGarageShuts()
    {
        string body = SelfTest("private IEnumerator SwCarWaits()", "private IEnumerator SwSecondPlayer(");
        int put = body.IndexOf("RunaMove(car", StringComparison.Ordinal);
        Assert.True(put > 0);
        int deleted = body.IndexOf("Overlay.Delete(car)", put, StringComparison.Ordinal);
        Assert.True(deleted > put && deleted < body.IndexOf("it shuts once the car has gone", StringComparison.Ordinal));
    }

    // A gate with a sensor may have opened for somebody: its shut places are read only once it says it's shut.
    [Fact]
    public void TheSelfTestLearnsADoorOnlyOnceItIsShut()
    {
        string body = SelfTest("private IEnumerator SwLearn(", "private Vector3 SwPath(");
        int shut = body.IndexOf("State() == 0", StringComparison.Ordinal);
        Assert.True(shut > 0 && shut < body.IndexOf("SwPoses(id)", StringComparison.Ordinal));
    }
}
