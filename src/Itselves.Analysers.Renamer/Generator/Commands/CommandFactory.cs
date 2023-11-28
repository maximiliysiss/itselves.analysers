using System;
using Itselves.Analysers.Renamer.Generator.Commands.Implementation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Itselves.Analysers.Renamer.Generator.Commands;

public static class CommandFactory
{
    public static ICommand Create(SyntaxNode syntaxNode) => syntaxNode switch
    {
        MethodDeclarationSyntax => _method,
        _ => throw new ArgumentOutOfRangeException(nameof(syntaxNode), syntaxNode, null)
    };

    private static readonly ICommand _method = new MethodCommand();
}
