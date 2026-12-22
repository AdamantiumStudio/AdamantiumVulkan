using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Works on what is named as in the description, GPUBuffer or GPUBuffer.destroy; stops at a name that is not
/// there.</summary>
public abstract class NamesPass(IReadOnlyCollection<string> names) : PreGeneratorPass
{
    private readonly HashSet<string> _found = [];

    public override void OnComplete()
    {
        var missing = names.Except(_found).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException("The description has nothing of the name: " +
                                                string.Join(", ", missing));
        }
    }

    protected bool IsNamed(Class owner, Declaration member) => IsNamed($"{owner.OriginalName}.{member.OriginalName}");

    protected bool IsNamed(string name)
    {
        if (!names.Contains(name)) return false;

        _found.Add(name);
        return true;
    }
}
