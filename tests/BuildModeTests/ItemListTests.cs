using System.Text;
using BuildModeSelfTest;
using Xunit;

public class ItemListTests
{
    private static string Add(string text) => ItemList.WithRecords(text, new StringBuilder("{\"id\":\"new\"}"));

    [Fact]
    public void IntoAnEmptyList() => Assert.Equal("{\"items\": [{\"id\":\"new\"}]}", Add("{\"items\": []}"));

    [Fact]
    public void BeforeTheFirstRecord() =>
        Assert.Equal("{\"items\": [{\"id\":\"new\"},{\"id\":\"a\"}]}", Add("{\"items\": [{\"id\":\"a\"}]}"));

    [Fact]
    public void NotIntoAListAfterTheItems() =>
        Assert.Equal("{\"items\": [{\"id\":\"new\"},{\"id\":\"a\"}], \"off\": [\"x\"]}", Add("{\"items\": [{\"id\":\"a\"}], \"off\": [\"x\"]}"));
}
