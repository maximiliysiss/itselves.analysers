# Itselves.Analysers.Renamer

`Itselves.Analysers.Renamer` is a Roslyn source generator that creates aliases for methods and properties annotated with `[Rename]`.

## Installation

```bash
dotnet add package Itselves.Analysers.Renamer
```

## Usage

Add `[Rename("NewName")]` to a method or property. The containing type must be `partial`; if the member is inside nested types, every containing type must be `partial`.

```csharp
using Itselves.Analysers.Renamer.Attributes;

public partial class Example
{
    [Rename("Foo2")]
    public string Foo() => "value";
}
```

The generator adds an alias into the same partial type:

```csharp
var example = new Example();
var value = example.Foo2();
```

## Methods

Aliases can be generated for static and instance methods, including methods with parameters, `ref`, `out`, `in`, optional parameters, return values, `void`, and generic constraints.

```csharp
using Itselves.Analysers.Renamer.Attributes;

public partial class Calculator
{
    [Rename("Add2")]
    public int Add(int left, int right) => left + right;
}
```

## Properties

Aliases can be generated for static and instance properties.

```csharp
using Itselves.Analysers.Renamer.Attributes;

public partial class Settings
{
    [Rename("DisplayName")]
    public string Name { get; set; } = "";
}
```

## Multiple aliases

Apply `[Rename]` more than once to generate several aliases for the same member.

```csharp
using Itselves.Analysers.Renamer.Attributes;

public partial class Commands
{
    [Rename("Run")]
    [Rename("Execute")]
    public void Start()
    {
    }
}
```

## Diagnostics

| Id | Severity | Description |
| --- | --- | --- |
| `RENAMER001` | Error | The containing type must be `partial` to generate the alias. |

## Notes

- `[Rename]` supports methods and properties.
- The generated alias forwards to the original member.
- The alias is generated in the same namespace and partial type as the original member.
