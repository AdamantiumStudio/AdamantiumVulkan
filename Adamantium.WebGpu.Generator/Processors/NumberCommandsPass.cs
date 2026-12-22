using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Extensions;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Numbers the calls both halves of the binding know, and declares the enum of them.</summary>
public sealed class NumberCommandsPass : PreGeneratorPass
{
    public override bool VisitTranslationUnit(TranslationUnit translationUnit)
    {
        var commands = new Enumeration
        {
            Name = "GpuCommand", InheritanceType = "int", AccessSpecifier = AccessSpecifier.Internal,
            Owner = translationUnit
        };

        // The call that lets go of an object, which the script has by hand.
        Add(commands, "Release");
        foreach (var @class in translationUnit.Classes.Cast<WebClass>())
        {
            var overloads = new Dictionary<string, int>();
            foreach (var call in @class.Calls)
            {
                call.CommandName = NameOf(@class, call, overloads);
                if (call.IsCommand) Add(commands, call.CommandName);
            }
        }

        translationUnit.AddDeclaration(commands);
        return true;
    }

    private static void Add(Enumeration commands, string name)
    {
        // The numbers begin with 1: 0 is no call.
        commands.Items.Add(new EnumerationItem
        {
            Name = name, Value = commands.Items.Count + 1, Enumeration = commands
        });
    }

    private static string NameOf(WebClass owner, WebMethod call, Dictionary<string, int> overloads)
    {
        var ownerName = owner.OriginalName.WithoutPrefix();
        var name = call.OriginalName.Capitalize();
        if (call.Kind == WebMethodKind.Set) return $"{ownerName}Set{name}";
        if (call.Kind == WebMethodKind.Get) return ownerName + name;

        overloads[name] = overloads.GetValueOrDefault(name) + 1;
        return ownerName + name + (overloads[name] == 1 ? "" : overloads[name]);
    }
}
