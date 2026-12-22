using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Generator.AST;

/// <summary>An interface of the description, or a mixin: the members several interfaces have.</summary>
public sealed class WebClass : Class
{
    public WebClass() => ClassType = ClassType.Class;

    public bool IsMixin { get; init; }

    public bool IsSetOfNames { get; init; }

    public List<WebClass> Mixins { get; } = [];

    public bool HasMembers => Properties.Count > 0 || Methods.Count > 0;

    public IEnumerable<Property> PlainProperties => Properties.Where(property => !GetterOf(property).IsCommand);

    public IEnumerable<Property> ObjectProperties => Properties.Where(property => GetterOf(property).IsCommand);

    public IEnumerable<WebMethod> Calls => Properties.Select(CallOf).Where(call => call != null)
        .Concat(Methods.Cast<WebMethod>());

    private static WebMethod GetterOf(Property property) => (WebMethod)property.Getter;

    private static WebMethod CallOf(Property property) =>
        GetterOf(property) is { IsCommand: true } getter ? getter : (WebMethod)property.Setter;
}
