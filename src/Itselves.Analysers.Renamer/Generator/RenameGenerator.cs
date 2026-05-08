using System.Collections.Generic;
using System.Linq;
using System.Text;
using Itselves.Analysers.Renamer.Extensions;
using Itselves.Analysers.Renamer.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Itselves.Analysers.Renamer.Generator;

/// <summary>
/// Generates method and property aliases for members annotated with <see cref="Attributes.RenameAttribute"/>.
/// </summary>
/// <remarks>
/// The generator emits aliases into the annotated member's containing partial type.
/// </remarks>
[Generator]
public sealed class RenameGenerator : ISourceGenerator
{
    private static readonly SymbolDisplayFormat _typeFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions:
        SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
        SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <inheritdoc />
    public void Initialize(GeneratorInitializationContext context)
        => context.RegisterForSyntaxNotifications(() => new RenameComponentReceiver());

    /// <inheritdoc />
    public void Execute(GeneratorExecutionContext context)
    {
        if (context.SyntaxReceiver is not RenameComponentReceiver receiver)
            return;

        const string attributeMetadataName = "Itselves.Analysers.Renamer.Attributes.RenameAttribute";
        var renameAttribute = context.Compilation.GetTypeByMetadataName(attributeMetadataName);
        if (renameAttribute is null)
            return;

        foreach (var node in receiver.Nodes)
        {
            var semanticModel = context.Compilation.GetSemanticModel(node.SyntaxTree);
            if (semanticModel.GetDeclaredSymbol(node) is not { } symbol)
                continue;

            foreach (var attribute in symbol.GetRenameAttributes(renameAttribute))
            {
                var alias = attribute.ConstructorArguments.FirstOrDefault().Value as string;
                if (string.IsNullOrWhiteSpace(alias))
                    continue;

                if (!symbol.IsPartial())
                {
                    var diagnostic = Diagnostic.Create(
                        descriptor: Rules.PartialTypeRule,
                        location: node.GetLocation(),
                        messageArgs: [symbol.ContainingType.ToDisplayString(), alias]);

                    context.ReportDiagnostic(diagnostic);

                    continue;
                }

                var source = GenerateSource(symbol, alias!);
                if (source is null)
                    continue;

                context.AddSource(
                    hintName: $"{symbol.GetHintName(alias)}.g.cs",
                    sourceText: SourceText.From(source, Encoding.UTF8));
            }
        }
    }

    private static string? GenerateSource(ISymbol symbol, string alias)
    {
        return symbol switch
        {
            IMethodSymbol method => method.GenerateTypeSource(GenerateMethod(method, alias), _typeFormat),
            IPropertySymbol property => property.GenerateTypeSource(GenerateProperty(property, alias), _typeFormat),
            _ => null
        };
    }

    private static string GenerateMethod(IMethodSymbol method, string alias)
    {
        var builder = new StringBuilder();
        var returnType = method.ReturnsVoid ? "void" : method.ReturnType.ToDisplayString(_typeFormat);

        builder.Append(method.DeclaredAccessibility.ToCodeString()).Append(' ');
        if (method.IsStatic)
            builder.Append("static ");
        builder.Append(returnType).Append(' ').Append(alias);

        if (method.TypeParameters.Length > 0)
            builder.Append('<').Append(string.Join(", ", method.TypeParameters.Select(static p => p.Name))).Append('>');

        builder.Append('(').Append(string.Join(", ", method.Parameters.Select(p => p.GetParameterDeclaration(_typeFormat)))).Append(')');

        foreach (var constraint in method.TypeParameters.GetTypeParameterConstraints(_typeFormat))
            builder.Append(' ').Append(constraint);

        builder.AppendLine();
        builder.AppendLine("{");
        builder.Append("    ");

        if (!method.ReturnsVoid)
            builder.Append("return ");

        builder.Append(method.Name);

        if (method.TypeParameters.Length > 0)
            builder.Append('<').Append(string.Join(", ", method.TypeParameters.Select(static p => p.Name))).Append('>');

        builder.Append('(').Append(string.Join(", ", method.Parameters.Select(p => p.GetParameterUsage()))).AppendLine(");");
        builder.Append('}');

        return builder.ToString();
    }

    private static string GenerateProperty(IPropertySymbol property, string alias)
    {
        var builder = new StringBuilder();

        builder.Append(property.DeclaredAccessibility.ToCodeString()).Append(' ');

        if (property.IsStatic)
            builder.Append("static ");

        builder.Append(property.Type.ToDisplayString(_typeFormat)).Append(' ').Append(alias).AppendLine();
        builder.AppendLine("{");

        if (property.GetMethod is not null)
        {
            builder.Append("    ");
            AppendAccessorAccessibility(builder, property, property.GetMethod);
            builder.Append("get => ").Append(property.Name).AppendLine(";");
        }

        if (property.SetMethod is not null)
        {
            builder.Append("    ");
            AppendAccessorAccessibility(builder, property, property.SetMethod);
            builder.Append("set => ").Append(property.Name).AppendLine(" = value;");
        }

        builder.Append('}');

        return builder.ToString();

        static void AppendAccessorAccessibility(StringBuilder builder, IPropertySymbol property, IMethodSymbol accessor)
        {
            if (accessor.DeclaredAccessibility != property.DeclaredAccessibility)
                builder.Append(accessor.DeclaredAccessibility.ToCodeString()).Append(' ');
        }
    }

    private sealed class RenameComponentReceiver : ISyntaxReceiver
    {
        public List<SyntaxNode> Nodes { get; } = [];

        public void OnVisitSyntaxNode(SyntaxNode syntaxNode)
        {
            if (syntaxNode is MemberDeclarationSyntax { AttributeLists.Count: > 0 })
                Nodes.Add(syntaxNode);
        }
    }
}
