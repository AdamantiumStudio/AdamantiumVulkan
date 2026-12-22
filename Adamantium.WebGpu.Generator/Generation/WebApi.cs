using Adamantium.WebGpu.Generator.Idl;

namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>The description as both halves of the binding take it: its types resolved and its calls numbered. Left out
/// are the types of events and exceptions, which a program does not make, and the members written by hand.</summary>
public sealed class WebApi
{
    public const int ReleaseCommand = 1;

    private static readonly HashSet<string> SkippedTypes =
    [
        "NavigatorGPU", "GPUPipelineError", "GPUPipelineErrorInit", "GPUPipelineErrorReason", "GPUUncapturedErrorEvent",
        "GPUUncapturedErrorEventInit"
    ];

    private static readonly HashSet<string> SkippedMembers =
        ["GPUBuffer.getMappedRange", "GPUDevice.onuncapturederror", "GPUCanvasContext.getConfiguration"];

    private readonly Dictionary<string, List<WebCommand>> _commandsOf = [];

    public WebApi(IdlDocument document)
    {
        Types = new TypeResolver(document);
        Enums = document.Enums.Values.Where(item => !SkippedTypes.Contains(item.Name)).ToList();
        Constants = document.Constants.Values.ToList();
        var structures = Types.Structures.Select(value => value.Name).ToHashSet();
        Structures = Types.Structures.Select(value => (value, MembersOf(document.Dictionaries[value.Name]))).ToList();
        Dictionaries = document.Dictionaries.Values
            .Where(item => !SkippedTypes.Contains(item.Name) && !structures.Contains(item.Name))
            .Select(item => (item, MembersOf(item))).ToList();
        Interfaces = document.Interfaces.Values.Where(item => !SkippedTypes.Contains(item.Name)).ToList();
        foreach (var item in Interfaces)
        {
            ReadCommands(item);
        }
    }

    public TypeResolver Types { get; }

    public IReadOnlyList<IdlEnum> Enums { get; }

    public IReadOnlyList<IdlConstants> Constants { get; }

    public IReadOnlyList<(WebType Type, IReadOnlyList<WebMember> Members)> Structures { get; }

    public IReadOnlyList<(IdlDictionary Dictionary, IReadOnlyList<WebMember> Members)> Dictionaries { get; }

    public IReadOnlyList<IdlInterface> Interfaces { get; }

    public List<WebCommand> Commands { get; } = [];

    /// <summary>The calls <paramref name="name"/> itself defines, without its mixins'.</summary>
    public IReadOnlyList<WebCommand> CommandsOf(string name) => _commandsOf[name];

    /// <summary>The attributes of <paramref name="item"/> that bring no object: read from the page at once.</summary>
    public IEnumerable<(IdlAttribute Attribute, WebType Type)> PlainAttributesOf(IdlInterface item) =>
        item.Attributes.Where(attribute => !SkippedMembers.Contains($"{item.Name}.{attribute.Name}"))
            .Select(attribute => (attribute, TypeOf(item, attribute)))
            .Where(pair => pair.Item2.Kind is not (WebTypeKind.Object or WebTypeKind.Promise));

    /// <summary>The interfaces whose base is <paramref name="name"/>.</summary>
    public IReadOnlyList<IdlInterface> DerivedFrom(string name) =>
        Interfaces.Where(item => item.Base == name).ToList();

    private IReadOnlyList<WebMember> MembersOf(IdlDictionary dictionary) =>
        dictionary.Members.Select(member => WebMember.From(member, Types)).ToList();

    private WebType TypeOf(IdlInterface item, IdlAttribute attribute)
    {
        // The usage of a buffer or a texture is described as a plain number.
        var flags = item.Name + "Usage";
        return attribute.Type.Name == "GPUFlagsConstant" && Constants.Any(constants => constants.Name == flags)
            ? new WebType(WebTypeKind.Flags, flags, Names.Type(flags))
            : Types.Resolve(attribute.Type);
    }

    private void ReadCommands(IdlInterface item)
    {
        _commandsOf.Add(item.Name, []);
        foreach (var attribute in item.Attributes)
        {
            if (SkippedMembers.Contains($"{item.Name}.{attribute.Name}")) continue;

            var type = TypeOf(item, attribute);
            var name = Names.Member(attribute.Name);
            if (type.Kind is WebTypeKind.Object or WebTypeKind.Promise)
            {
                Add(item, name, attribute.Name, type, [], WebCommandKind.Get);
            }
            else if (!attribute.IsReadOnly)
            {
                var value = new WebMember("value", type, true, null);
                Add(item, "Set" + name, attribute.Name, Types.Resolve(IdlType.Named("undefined")), [value],
                    WebCommandKind.Set);
            }
        }

        foreach (var overloads in item.Methods.GroupBy(method => method.Name))
        {
            if (SkippedMembers.Contains($"{item.Name}.{overloads.Key}")) continue;

            // Of a list and a typed array the second is taken: the script reads it in place.
            var inPlace = overloads.Where(method => method.Parameters.Any(IsWords)).ToList();
            var number = 0;
            foreach (var method in inPlace.Count > 0 ? inPlace : overloads.ToList())
            {
                var suffix = number++ == 0 ? "" : number.ToString();
                Add(item, Names.Member(method.Name) + suffix, method.Name, Types.Resolve(method.Returns),
                    ParametersOf(method), WebCommandKind.Call);
            }
        }
    }

    private void Add(IdlInterface item, string name, string scriptName, WebType returns,
        IReadOnlyList<WebMember> parameters, WebCommandKind kind)
    {
        // A plain value is asked of the page at once, not with the numbered commands.
        var isPlain = returns.Kind is not (WebTypeKind.Nothing or WebTypeKind.Object or WebTypeKind.Promise);
        var number = isPlain ? 0 : ReleaseCommand + 1 + Commands.Count;
        var command = new WebCommand(number, item.Name, name, scriptName, returns, parameters, kind);
        _commandsOf[item.Name].Add(command);
        if (!isPlain) Commands.Add(command);
    }

    private static bool IsWords(IdlMember parameter) => parameter.Type.Name == "Uint32Array";

    private IReadOnlyList<WebMember> ParametersOf(IdlMethod method)
    {
        var parameters = new List<WebMember>();
        for (var i = 0; i < method.Parameters.Count; i++)
        {
            var parameter = WebMember.From(method.Parameters[i], Types);
            parameters.Add(parameter);

            // A span has its own start and length: the parameters that say them for an array are left out.
            if (parameter.Type.Kind == WebTypeKind.Words) i += 2;
            if (parameter.Type.Kind != WebTypeKind.Bytes) continue;

            while (i + 1 < method.Parameters.Count && !method.Parameters[i + 1].IsRequired) i++;
        }

        return parameters;
    }
}
