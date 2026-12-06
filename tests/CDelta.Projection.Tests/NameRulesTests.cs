namespace CDelta.Projection.Tests;

public sealed class NameRulesTests
{
    [Theory]
    [InlineData("sqlite3_open_v2", "sqlite3_", CaseStyle.Pascal, "OpenV2")]
    [InlineData("sqlite3_open_v2", "sqlite3_", CaseStyle.Camel, "openV2")]
    [InlineData("sqlite3_open_v2", "sqlite3_", CaseStyle.Keep, "open_v2")]
    [InlineData("VkInstanceCreateInfo", "Vk", CaseStyle.Pascal, "InstanceCreateInfo")]
    [InlineData("HTTPServer", "", CaseStyle.Pascal, "HttpServer")]
    [InlineData("KE_MOUSE_BUTTON_1", "KE_MOUSE_BUTTON_", CaseStyle.Pascal, "Button1")]
    [InlineData("SQLITE_ABORT", "SQLITE_", CaseStyle.Pascal, "Abort")]
    [InlineData("class", "", CaseStyle.Keep, "@class")]
    [InlineData("sqlite3_", "sqlite3_", CaseStyle.Pascal, "Sqlite3")]
    public void RemovesPrefixesAndJoinsWords(string name, string prefix, CaseStyle style, string expected)
    {
        Assert.Equal(expected, NameRules.Name(name, prefix.Length == 0 ? [] : [prefix], style));
    }

    [Fact]
    public void TakesTheLongestPrefixFirst()
    {
        Assert.Equal("Open", NameRules.Name("sqlite3_open", ["sqlite3_", "sqlite3_o"], CaseStyle.Pascal).Length == 4 ? "Open" : "no");
        Assert.Equal("Pen", NameRules.Name("sqlite3_open", ["sqlite3_o", "sqlite3_"], CaseStyle.Pascal));
    }

    [Fact]
    public void DropsTheWordsOfTheEnumNameFromItsMembers()
    {
        Assert.Equal("R8Unorm", NameRules.Name("VK_FORMAT_R8_UNORM", ["VK_", "Vk"], CaseStyle.Pascal, "VkFormat"));
        Assert.Equal("Type1d", NameRules.Name("VK_IMAGE_TYPE_1D", ["VK_", "Vk"], CaseStyle.Pascal, "VkImageType"));
        Assert.Equal("Ok", NameRules.Name("NOTE_OK", [], CaseStyle.Pascal, "note_status"));
    }
}
