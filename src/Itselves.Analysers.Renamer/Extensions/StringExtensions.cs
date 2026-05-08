using System.Linq;

namespace Itselves.Analysers.Renamer.Extensions;

internal static class StringExtensions
{
    public static string Indent(this string source, int level)
    {
        var indent = new string(' ', level * 4);
        var lines = source.Replace("\r\n", "\n").Split('\n');
        return string.Join("\n", lines.Select(line => line.Length == 0 ? line : indent + line)) + "\n";
    }
}
