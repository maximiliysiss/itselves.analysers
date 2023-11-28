using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Itselves.Analysers.Renamer.Generator.Commands.Implementation;

public sealed class MethodCommand : ICommand
{
    public (string name, string source) Generate(Context context)
    {
        if (context.Symbol is not IMethodSymbol symbol)
            throw new ArgumentException();

        var returnType = symbol.ReturnsVoid
            ? "void"
            : symbol.ReturnType.ToDisplayString(
                new SymbolDisplayFormat(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces));
        var returnStatement = symbol.ReturnsVoid ? string.Empty : "return";

        var attribute = symbol.GetAttributes().FirstOrDefault(c => c.AttributeClass.Name == "RenameAttribute");
        if (attribute is null)
            throw new ArgumentException();

        var typedConstant = attribute.ConstructorArguments.First();

        return ($"{context.Parent.Name}_{symbol.Name}", $@"
// auto-generated //

namespace {context.Parent.Namespace}
{{
    public static partial class {context.Parent.Name}
    {{
        public static {returnType} {typedConstant.Value}()
        {{
            {returnStatement} {symbol.Name}();
        }}
    }}
}}
");
    }
}
