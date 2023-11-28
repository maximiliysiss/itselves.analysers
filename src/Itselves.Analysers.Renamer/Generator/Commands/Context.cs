using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Itselves.Analysers.Renamer.Generator.Commands;

public sealed class Context
{
    public Context(ISymbol? Symbol, SyntaxNode Node, Context.Container Parent)
    {
        this.Symbol = Symbol;
        this.Node = Node;
        this.Parent = Parent;
    }

    public static Context? Create(SyntaxNode node, GeneratorExecutionContext context)
    {
        if (node.Parent is not TypeDeclarationSyntax typeDeclaration)
            return null;

        var isPartial = typeDeclaration.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword));
        var parentName = typeDeclaration.Identifier.Text;
        var parentNamespace = ((NamespaceDeclarationSyntax)typeDeclaration.Parent).Name.ToString();

        var container = new Container(parentName, parentNamespace, isPartial);

        var semanticModel = context.Compilation.GetSemanticModel(node.SyntaxTree);

        var symbol = semanticModel.GetDeclaredSymbol(node);

        return new Context(symbol, node, container);
    }

    public sealed class Container
    {
        public Container(string Name, string Namespace, bool IsPartial)
        {
            this.Name = Name;
            this.Namespace = Namespace;
            this.IsPartial = IsPartial;
        }

        public string Name { get; }
        public string Namespace { get; }
        public bool IsPartial { get; }
    }

    public ISymbol? Symbol { get; }
    public SyntaxNode Node { get; }
    public Context.Container Parent { get; }
}
