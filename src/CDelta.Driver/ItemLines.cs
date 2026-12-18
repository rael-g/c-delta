using System.Xml;
using System.Xml.Linq;

namespace CDelta.Driver;

internal static class ItemLines
{
    private const string IncludeAttribute = "Include";
    private const int UnknownLine = 0;

    public static int Of(string file, string item, Func<string, bool> include)
    {
        var document = XDocument.Load(file, LoadOptions.SetLineInfo);
        return document.Descendants()
            .Where(element => element.Name.LocalName == item && element.Attribute(IncludeAttribute)?.Value is { } written && include(written))
            .Select(element => ((IXmlLineInfo)element).LineNumber)
            .FirstOrDefault(UnknownLine);
    }
}
