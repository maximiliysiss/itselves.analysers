using System;
using Itselves.Analysers.Renamer.Attributes;
using Xunit;

namespace Itselves.Analysers.Renamer.Tests
{
    public class RenameGeneratorTests
    {
        [Fact]
        public void Test()
        {
            var hello = StaticClass.FooMethod();
            StaticClass.Tmp();
        }
    }

    public static partial class StaticClass
    {
        [Rename("Tmp")]
        public static string FooMethod() => string.Empty;

        public static string a;

        public static string B { get; set; }
    }
}
