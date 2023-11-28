namespace Itselves.Analysers.Renamer.Generator.Commands;

public interface ICommand
{
    (string name, string source) Generate(Context context);
}
