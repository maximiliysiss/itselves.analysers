using System;
using System.Collections.Generic;
using System.Linq;
using Itselves.Analysers.Renamer.Attributes;
using Itselves.Analysers.Renamer.Generator.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Itselves.Analysers.Renamer.Generator;

[Generator]
public sealed class RenameGenerator : ISourceGenerator
{
    public void Initialize(GeneratorInitializationContext context)
    {
        context.RegisterForSyntaxNotifications(() => new RenameComponentReceiver());
    }

    public void Execute(GeneratorExecutionContext context)
    {
        if (context.SyntaxReceiver is not RenameComponentReceiver receiver)
            return;

        foreach (var node in receiver.Nodes)
        {
            var commandContext = Context.Create(node, context);
            if (commandContext is null)
                return;

            var command = CommandFactory.Create(node);

            var (name, source) = command.Generate(commandContext);
            context.AddSource($"{name}.g.cs", source);
        }
    }

    private sealed class RenameComponentReceiver : ISyntaxReceiver
    {
        private readonly Type _attributeType = typeof(RenameAttribute);

        public List<SyntaxNode> Nodes { get; } = new();

        public void OnVisitSyntaxNode(SyntaxNode syntaxNode)
        {
            if (HasAttribute())
                Nodes.Add(syntaxNode);

            return;

            bool HasAttribute()
                => syntaxNode is MemberDeclarationSyntax { AttributeLists.Count: > 0 } method &&
                   method.AttributeLists.Any(ats => ats.Attributes.Any(a => _attributeType.Name.StartsWith(a.Name.ToString())));
        }
    }
}
