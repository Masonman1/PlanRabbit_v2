using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Metrics;

public static class Program
{
    public static int Main()
    {
        var findings = Walk();
        var path = Path.Combine(RepoRoot(), ".ai", "metrics.json");
        var json = JsonSerializer.Serialize(new { findings }) + "\n";
        File.WriteAllText(path, json);
        return 0;
    }

    private static string[] Walk()
    {
        return new MemberWalk(RepoRoot()).Collect();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "files.csv"))
                && Directory.Exists(Path.Combine(dir.FullName, ".ai")))
                return dir.FullName;

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root was not found.");
    }

    private enum SiteKind
    {
        Body,
        InstanceInitializer,
        StaticInitializer,
        Always
    }

    /// <summary>
    /// Generated XAML hookup lives under obj, which this walk skips, so event attributes and element tags are the uses.
    /// </summary>
    private sealed class MemberWalk
    {
        private static readonly Regex ClassPattern = new(
            "x:Class\\s*=\\s*\"([^\"]+)\"",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex ElementPattern = new(
            "<\\s*(?:[\\w.]+:)?([A-Za-z_][\\w]*)",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex AttributePattern = new(
            "([A-Za-z_][\\w.:]*)\\s*=\\s*\"([A-Za-z_][\\w]*)\"",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex NamedElementPattern = new(
            "<((?:[\\w.]+:)?[\\w.]+)[^<>]*?\\sx:Name\\s*=\\s*\"([A-Za-z_][\\w]*)\"",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex XmlnsPattern = new(
            "xmlns(?::([A-Za-z_][\\w.]*))?\\s*=\\s*\"([^\"]+)\"",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex DisplayPathPattern = new(
            "DisplayMemberPath\\s*=\\s*\"([A-Za-z_][\\w]*)\"",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex BindingPathPattern = new(
            "\\{Binding\\s+(?:Path\\s*=\\s*)?([A-Za-z_][\\w]*)",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly string[] PresentationNamespaces =
        {
            "System.Windows.Controls",
            "System.Windows.Controls.Primitives",
            "System.Windows.Controls.Ribbon",
            "System.Windows.Shapes",
            "System.Windows.Documents",
            "System.Windows",
            "System.Windows.Media",
            "System.Windows.Input"
        };

        private readonly string _repo;
        private readonly string _src;
        private readonly List<INamedTypeSymbol> _types = new();
        private readonly HashSet<INamedTypeSymbol> _typeSet = new(SymbolEqualityComparer.Default);
        private readonly HashSet<ISymbol> _candidates = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<ISymbol, HashSet<ISymbol>> _bodyUses = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, HashSet<ISymbol>> _instanceInitializers = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<INamedTypeSymbol, HashSet<ISymbol>> _staticInitializers = new(SymbolEqualityComparer.Default);
        private readonly List<ISymbol> _always = new();
        private readonly Dictionary<INamedTypeSymbol, XamlUse> _xaml = new(SymbolEqualityComparer.Default);
        private readonly Dictionary<string, HashSet<string>> _markupNames = new(StringComparer.Ordinal);
        private readonly HashSet<ISymbol> _reached = new(SymbolEqualityComparer.Default);
        private readonly HashSet<INamedTypeSymbol> _instanceOnce = new(SymbolEqualityComparer.Default);
        private readonly HashSet<INamedTypeSymbol> _staticOnce = new(SymbolEqualityComparer.Default);
        private SemanticModel _model = null!;

        public MemberWalk(string repo)
        {
            _repo = repo;
            _src = Path.GetFullPath(Path.Combine(repo, "src"));
        }

        public string[] Collect()
        {
            var parse = new CSharpParseOptions(LanguageVersion.Preview);
            var trees = new List<SyntaxTree>();
            foreach (var file in SourceFiles("*.cs"))
            {
                var text = ImplicitUsings(file) + File.ReadAllText(file);
                trees.Add(CSharpSyntaxTree.ParseText(text, parse, path: file, encoding: Encoding.UTF8));
            }

            var compilation = CSharpCompilation.Create(
                "MetricsWalk",
                syntaxTrees: trees,
                references: Metadata(),
                options: new CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary,
                    nullableContextOptions: NullableContextOptions.Enable,
                    metadataImportOptions: MetadataImportOptions.All));
            var names = NameFields(compilation);
            if (names is not null)
                compilation = compilation.AddSyntaxTrees(names);

            foreach (var tree in compilation.SyntaxTrees)
            {
                _model = compilation.GetSemanticModel(tree, ignoreAccessibility: true);
                foreach (var node in tree.GetRoot().DescendantNodes())
                {
                    if (node is BaseTypeDeclarationSyntax && _model.GetDeclaredSymbol(node) is INamedTypeSymbol type)
                        AddType(type);

                    NoteNode(node);
                }
            }

            LoadXaml(compilation);
            ReachFromRoots();
            return Describe();
        }

        private void ReachFromRoots()
        {
            var pending = new Stack<ISymbol>();
            foreach (var symbol in _always)
                pending.Push(symbol);

            foreach (var type in _types)
            {
                foreach (var member in type.GetMembers())
                {
                    if (member is IMethodSymbol method && IsEntry(method))
                        pending.Push(method);
                    if (member is IMethodSymbol marked && IsModuleInitializer(marked))
                        pending.Push(marked);
                }

                if (!IsWindowsApplication(type))
                    continue;

                foreach (var constructor in type.InstanceConstructors)
                    pending.Push(constructor);
            }

            Drain(pending);
        }

        private void Drain(Stack<ISymbol> pending)
        {
            while (pending.Count > 0)
            {
                var symbol = pending.Pop().OriginalDefinition;
                if (!_reached.Add(symbol))
                    continue;

                if (_bodyUses.TryGetValue(symbol, out var uses))
                {
                    foreach (var use in uses)
                        pending.Push(use);
                }

                if (symbol is IMethodSymbol method)
                    EnqueueMethod(method, pending);
                else if (symbol is IPropertySymbol property)
                    EnqueueOverrides(property, pending);
            }
        }

        private void EnqueueMethod(IMethodSymbol method, Stack<ISymbol> pending)
        {
            var type = method.ContainingType?.OriginalDefinition;
            if (type is null || !_typeSet.Contains(type))
                return;

            if (method.MethodKind == MethodKind.Constructor && !method.IsStatic)
                EnqueueConstructed(method, pending);
            else if (method.IsStatic && method.MethodKind != MethodKind.Constructor)
                EnqueueStatic(type, pending);

            EnqueueOverrides(method, pending);
            if (type.TypeKind == TypeKind.Interface)
                EnqueueImplementations(method, pending);
        }

        private void EnqueueConstructed(IMethodSymbol constructor, Stack<ISymbol> pending)
        {
            var type = constructor.ContainingType.OriginalDefinition;
            EnqueueStatic(type, pending);
            EnqueueInitializers(_instanceInitializers, type, pending, _instanceOnce);
            EnqueueImplicitBase(constructor, pending);
            EnqueueFrameworkMembers(type, pending);
            EnqueueXaml(type, pending);
            foreach (var member in type.GetMembers())
            {
                if (member is IMethodSymbol { MethodKind: MethodKind.Destructor } destructor)
                    pending.Push(destructor);
            }
        }

        private void EnqueueStatic(INamedTypeSymbol type, Stack<ISymbol> pending)
        {
            type = type.OriginalDefinition;
            EnqueueInitializers(_staticInitializers, type, pending, _staticOnce);
            foreach (var constructor in type.StaticConstructors)
                pending.Push(constructor);
        }

        private static void EnqueueInitializers(
            Dictionary<INamedTypeSymbol, HashSet<ISymbol>> map,
            INamedTypeSymbol type,
            Stack<ISymbol> pending,
            HashSet<INamedTypeSymbol> once)
        {
            if (!once.Add(type))
                return;

            if (!map.TryGetValue(type, out var symbols))
                return;

            foreach (var symbol in symbols)
                pending.Push(symbol);
        }

        private void EnqueueImplicitBase(IMethodSymbol constructor, Stack<ISymbol> pending)
        {
            if (HasExplicitInitializer(constructor))
                return;

            var baseType = constructor.ContainingType.BaseType;
            if (baseType is null)
                return;

            foreach (var candidate in baseType.InstanceConstructors)
            {
                if (candidate.Parameters.Length == 0)
                {
                    pending.Push(candidate);
                    return;
                }
            }
        }

        private void EnqueueFrameworkMembers(INamedTypeSymbol type, Stack<ISymbol> pending)
        {
            foreach (var member in type.GetMembers())
            {
                if (member is IMethodSymbol method && OverridesExternal(method))
                    pending.Push(method);
                if (member is IPropertySymbol property && OverridesExternal(property))
                {
                    pending.Push(property);
                    if (property.GetMethod is not null)
                        pending.Push(property.GetMethod);
                    if (property.SetMethod is not null)
                        pending.Push(property.SetMethod);
                }
            }
        }

        private void EnqueueXaml(INamedTypeSymbol type, Stack<ISymbol> pending)
        {
            if (!_xaml.TryGetValue(type, out var use))
                return;

            foreach (var handler in use.Handlers)
                pending.Push(handler);
            foreach (var constructor in use.ElementConstructors)
                pending.Push(constructor);
        }

        private void EnqueueOverrides(ISymbol symbol, Stack<ISymbol> pending)
        {
            if (symbol is IMethodSymbol method)
            {
                if (method.IsStatic || method.MethodKind == MethodKind.Constructor)
                    return;
                if (!method.IsVirtual && !method.IsAbstract && !method.IsOverride)
                    return;
            }
            else if (symbol is IPropertySymbol property)
            {
                if (property.IsStatic || (!property.IsVirtual && !property.IsAbstract && !property.IsOverride))
                    return;
            }
            else
            {
                return;
            }

            foreach (var type in _types)
            {
                foreach (var member in type.GetMembers(symbol.Name))
                {
                    if (member is IMethodSymbol candidate && OverridesChain(candidate, symbol))
                        pending.Push(candidate);
                    if (member is IPropertySymbol candidateProperty && OverridesChain(candidateProperty, symbol))
                    {
                        pending.Push(candidateProperty);
                        if (candidateProperty.GetMethod is not null)
                            pending.Push(candidateProperty.GetMethod);
                        if (candidateProperty.SetMethod is not null)
                            pending.Push(candidateProperty.SetMethod);
                    }
                }
            }
        }

        private void EnqueueImplementations(IMethodSymbol method, Stack<ISymbol> pending)
        {
            foreach (var type in _types)
            {
                var implementation = type.FindImplementationForInterfaceMember(method);
                if (implementation is not null)
                    pending.Push(implementation);
            }
        }

        private string[] Describe()
        {
            var rows = new List<(string Text, ISymbol Symbol, string Path)>();
            foreach (var symbol in _candidates)
            {
                if (IsUsed(symbol))
                    continue;

                var path = RelativePath(symbol);
                if (path is null)
                    continue;

                rows.Add((path + " " + SimpleSentence(symbol), symbol, path));
            }

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in rows)
                counts[row.Text] = counts.TryGetValue(row.Text, out var count) ? count + 1 : 1;

            var findings = new List<string>(rows.Count);
            foreach (var row in rows)
            {
                var text = counts[row.Text] == 1
                    ? row.Text
                    : row.Path + " " + TypedSentence(row.Symbol);
                findings.Add(text);
            }

            findings.Sort(StringComparer.Ordinal);
            return findings.Distinct(StringComparer.Ordinal).ToArray();
        }

        private bool IsUsed(ISymbol symbol)
        {
            if (_reached.Contains(symbol.OriginalDefinition))
                return true;

            if (symbol is not IPropertySymbol property)
                return false;

            var declared = RelativePath(property);
            if (declared is not null
                && _markupNames.TryGetValue(declared, out var markup)
                && markup.Contains(property.Name))
                return true;

            if (property.GetMethod is not null && _reached.Contains(property.GetMethod.OriginalDefinition))
                return true;

            return property.SetMethod is not null && _reached.Contains(property.SetMethod.OriginalDefinition);
        }

        private string SimpleSentence(ISymbol symbol)
        {
            if (symbol is IMethodSymbol constructor && constructor.MethodKind == MethodKind.Constructor)
            {
                var peers = 0;
                foreach (var candidate in constructor.ContainingType.InstanceConstructors)
                {
                    if (!candidate.IsImplicitlyDeclared)
                        peers++;
                }

                if (peers > 1)
                    return "The " + constructor.ContainingType.Name + " constructor (" + Signature(constructor) + ") is an unused method.";

                return "The " + constructor.ContainingType.Name + " constructor is an unused method.";
            }

            var name = MemberName(symbol, typed: symbol.ContainingType?.ContainingType is not null);
            if (symbol is IMethodSymbol method && OverloadCount(method) > 1)
                name += "(" + Signature(method) + ")";

            return name + " is an unused " + Kind(symbol) + ".";
        }

        private static string TypedSentence(ISymbol symbol)
        {
            if (symbol is IMethodSymbol constructor && constructor.MethodKind == MethodKind.Constructor)
                return "The " + constructor.ContainingType.ToDisplayString() + " constructor (" + Signature(constructor) + ") is an unused method.";

            var name = MemberName(symbol, typed: true);
            if (symbol is IMethodSymbol method)
                name += "(" + Signature(method) + ")";

            return name + " is an unused " + Kind(symbol) + ".";
        }

        private static string MemberName(ISymbol symbol, bool typed)
        {
            var name = symbol is IPropertySymbol { IsIndexer: true } ? "this" : symbol.Name;
            if (!typed || symbol.ContainingType is null)
                return name;

            return symbol.ContainingType.Name + "." + name;
        }

        private static string Kind(ISymbol symbol)
        {
            if (symbol is IFieldSymbol)
                return "field";

            if (symbol is IPropertySymbol)
                return "property";

            return "method";
        }

        private static string Signature(IMethodSymbol method)
        {
            var parts = new string[method.Parameters.Length];
            for (var index = 0; index < method.Parameters.Length; index++)
                parts[index] = method.Parameters[index].Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

            return string.Join(", ", parts);
        }

        private static int OverloadCount(IMethodSymbol method)
        {
            var count = 0;
            foreach (var member in method.ContainingType.GetMembers(method.Name))
            {
                if (member is IMethodSymbol peer && IsReportedMethod(peer))
                    count++;
            }

            return count;
        }

        private void NoteNode(SyntaxNode node)
        {
            if (node is CommonForEachStatementSyntax forEach)
            {
                var info = _model.GetForEachStatementInfo(forEach);
                Note(forEach, info.GetEnumeratorMethod);
                Note(forEach, info.MoveNextMethod);
                Note(forEach, info.CurrentProperty);
                Note(forEach, info.DisposeMethod);
            }

            var operation = _model.GetOperation(node);
            if (operation is null || operation.Syntax != node)
            {
                if (node is ExpressionSyntax)
                    NoteInfo(node, _model.GetSymbolInfo(node));
                return;
            }

            switch (operation)
            {
                case IFieldReferenceOperation field when !IsPureWrite(field):
                    Note(node, field.Field);
                    break;
                case IPropertyReferenceOperation property:
                    NoteProperty(node, property);
                    break;
                case IInvocationOperation invocation:
                    Note(node, invocation.TargetMethod);
                    break;
                case IMethodReferenceOperation method:
                    Note(node, method.Method);
                    break;
                case IConversionOperation conversion:
                    NoteDelegateTarget(node, conversion.Operand);
                    break;
                case IDelegateCreationOperation creation:
                    NoteDelegateTarget(node, creation.Target);
                    break;
                case IObjectCreationOperation creation:
                    Note(node, creation.Constructor);
                    break;
                case IEventAssignmentOperation assignment:
                    if (assignment.EventReference is IEventReferenceOperation referencedEvent)
                        Note(node, assignment.Adds ? referencedEvent.Event.AddMethod : referencedEvent.Event.RemoveMethod);
                    NoteDelegateTarget(node, assignment.HandlerValue);
                    break;
                case IEventReferenceOperation referenced:
                    Note(node, referenced.Event);
                    break;
                case IPropertySubpatternOperation subpattern when subpattern.Member is IMemberReferenceOperation member:
                    Note(node, member.Member);
                    break;
                case IInvalidOperation:
                    NoteInfo(node, _model.GetSymbolInfo(node));
                    break;
                default:
                    if (node is ExpressionSyntax)
                        NoteInfo(node, _model.GetSymbolInfo(node));
                    break;
            }
        }

        private void NoteDelegateTarget(SyntaxNode node, IOperation? operation)
        {
            switch (operation)
            {
                case IMethodReferenceOperation method:
                    Note(node, method.Method);
                    break;
                case IDelegateCreationOperation creation:
                    NoteDelegateTarget(node, creation.Target);
                    break;
                case IConversionOperation conversion:
                    NoteDelegateTarget(node, conversion.Operand);
                    break;
            }
        }

        private void NoteProperty(SyntaxNode node, IPropertyReferenceOperation property)
        {
            if (property.Parent is INameOfOperation)
            {
                Note(node, property.Property);
                return;
            }

            if (IsPureWrite(property))
            {
                Note(node, (ISymbol?)property.Property.SetMethod ?? property.Property);
                return;
            }

            Note(node, (ISymbol?)property.Property.GetMethod ?? property.Property);
        }

        private void NoteInfo(SyntaxNode node, SymbolInfo info)
        {
            if (info.Symbol is not null)
                NoteBound(node, info.Symbol);
            else if (info.CandidateSymbols.Length == 1)
                NoteBound(node, info.CandidateSymbols[0]);
        }

        private void NoteBound(SyntaxNode node, ISymbol symbol)
        {
            if (symbol is IFieldSymbol && IsSyntaxPureWrite(node))
                return;

            if (symbol is IPropertySymbol property && IsSyntaxPureWrite(node))
            {
                Note(node, property.SetMethod ?? symbol);
                return;
            }

            if (symbol is IPropertySymbol read)
            {
                Note(node, read.GetMethod ?? symbol);
                return;
            }

            Note(node, symbol);
        }

        private void Note(SyntaxNode node, ISymbol? symbol)
        {
            if (symbol is null)
                return;

            if (symbol is IMethodSymbol { ReducedFrom: { } reduced })
                symbol = reduced;

            symbol = symbol.OriginalDefinition;
            if (symbol is not (IFieldSymbol or IMethodSymbol or IPropertySymbol or IEventSymbol))
                return;

            if (symbol is IErrorTypeSymbol || symbol.ContainingType is IErrorTypeSymbol)
                return;

            switch (Classify(node, out var container))
            {
                case SiteKind.InstanceInitializer:
                    Add(_instanceInitializers, (INamedTypeSymbol)container!, symbol);
                    break;
                case SiteKind.StaticInitializer:
                    Add(_staticInitializers, (INamedTypeSymbol)container!, symbol);
                    break;
                case SiteKind.Body:
                    Add(_bodyUses, container!, symbol);
                    break;
                default:
                    _always.Add(symbol);
                    break;
            }
        }

        private SiteKind Classify(SyntaxNode node, out ISymbol? container)
        {
            container = null;
            for (var ancestor = node; ancestor is not null; ancestor = ancestor.Parent)
            {
                if (ancestor is EqualsValueClauseSyntax equals)
                {
                    if (equals.Parent is VariableDeclaratorSyntax declarator
                        && _model.GetDeclaredSymbol(declarator) is IFieldSymbol field)
                    {
                        container = field.ContainingType.OriginalDefinition;
                        return field.IsStatic ? SiteKind.StaticInitializer : SiteKind.InstanceInitializer;
                    }

                    if (equals.Parent is PropertyDeclarationSyntax propertySyntax
                        && _model.GetDeclaredSymbol(propertySyntax) is IPropertySymbol property)
                    {
                        container = property.ContainingType.OriginalDefinition;
                        return property.IsStatic ? SiteKind.StaticInitializer : SiteKind.InstanceInitializer;
                    }
                }

                if (ancestor is AccessorDeclarationSyntax accessor
                    && _model.GetDeclaredSymbol(accessor) is IMethodSymbol accessorMethod)
                {
                    container = accessorMethod.OriginalDefinition;
                    return SiteKind.Body;
                }

                if (ancestor is ArrowExpressionClauseSyntax arrow
                    && arrow.Parent is PropertyDeclarationSyntax propertyNode
                    && _model.GetDeclaredSymbol(propertyNode) is IPropertySymbol arrowProperty)
                {
                    container = (arrowProperty.GetMethod ?? (ISymbol)arrowProperty).OriginalDefinition;
                    return SiteKind.Body;
                }

                if (ancestor is LocalFunctionStatementSyntax)
                    continue;

                if (ancestor is BaseMethodDeclarationSyntax
                    && _model.GetDeclaredSymbol(ancestor) is IMethodSymbol method)
                {
                    container = method.OriginalDefinition;
                    return SiteKind.Body;
                }
            }

            return SiteKind.Always;
        }

        private void AddType(INamedTypeSymbol type)
        {
            type = type.OriginalDefinition;
            if (!_typeSet.Add(type))
                return;

            if (HasSource(type))
            {
                _types.Add(type);
                foreach (var member in type.GetMembers())
                    AddCandidate(member);
            }

            foreach (var nested in type.GetTypeMembers())
                AddType(nested);
        }

        private void AddCandidate(ISymbol member)
        {
            if (IsCompilerGenerated(member))
                return;

            if (member is IFieldSymbol field)
            {
                if (field.ContainingType.TypeKind == TypeKind.Enum)
                    return;
                if (RelativePath(field) is null)
                    return;
                _candidates.Add(field.OriginalDefinition);
                return;
            }

            if (member is IPropertySymbol property)
            {
                if (RelativePath(property) is null)
                    return;
                _candidates.Add(property.OriginalDefinition);
                return;
            }

            if (member is IMethodSymbol method && IsReportedMethod(method) && RelativePath(method) is not null)
                _candidates.Add(method.OriginalDefinition);
        }

        private SyntaxTree? NameFields(CSharpCompilation compilation)
        {
            var fields = new Dictionary<string, List<(string Type, string Name)>>(StringComparer.Ordinal);
            foreach (var file in SourceFiles("*.xaml"))
            {
                var text = File.ReadAllText(file);
                var classMatch = ClassPattern.Match(text);
                if (!classMatch.Success)
                    continue;

                var className = classMatch.Groups[1].Value;
                var namespaces = XmlNamespaces(text);
                foreach (Match element in NamedElementPattern.Matches(text))
                {
                    var typeName = ResolveTag(compilation, namespaces, element.Groups[1].Value);
                    var fieldName = element.Groups[2].Value;
                    if (typeName is null)
                        continue;

                    if (!fields.TryGetValue(className, out var list))
                    {
                        list = new List<(string Type, string Name)>();
                        fields.Add(className, list);
                    }

                    var exists = false;
                    foreach (var field in list)
                    {
                        if (field.Name == fieldName)
                        {
                            exists = true;
                            break;
                        }
                    }

                    if (!exists)
                        list.Add((typeName, fieldName));
                }
            }

            if (fields.Count == 0)
                return null;

            var builder = new StringBuilder();
            foreach (var pair in fields)
            {
                var fullName = pair.Key;
                var dot = fullName.LastIndexOf('.');
                if (dot <= 0)
                    continue;

                builder.Append("namespace ").Append(fullName[..dot]).Append("\n{\npublic partial class ").Append(fullName[(dot + 1)..]).Append("\n{\n");
                foreach (var field in pair.Value)
                    builder.Append("private global::").Append(field.Type).Append(' ').Append(field.Name).Append(";\n");
                builder.Append("}\n}\n");
            }

            var code = builder.ToString();
            if (code.Length == 0)
                return null;

            return CSharpSyntaxTree.ParseText(
                code,
                new CSharpParseOptions(LanguageVersion.Preview),
                path: Path.Combine(_repo, "xaml-names.cs"),
                encoding: Encoding.UTF8);
        }

        private static Dictionary<string, string> XmlNamespaces(string text)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match match in XmlnsPattern.Matches(text))
            {
                var prefix = match.Groups[1].Success ? match.Groups[1].Value : "";
                var value = match.Groups[2].Value;
                const string clr = "clr-namespace:";
                if (value.StartsWith(clr, StringComparison.Ordinal))
                {
                    var ns = value[clr.Length..];
                    var semi = ns.IndexOf(';');
                    if (semi >= 0)
                        ns = ns[..semi];
                    map[prefix] = ns;
                }
                else if (value == "http://schemas.microsoft.com/winfx/2006/xaml/presentation")
                {
                    map[prefix] = "presentation";
                }
            }

            return map;
        }

        private static string? ResolveTag(Compilation compilation, Dictionary<string, string> namespaces, string tag)
        {
            var colon = tag.IndexOf(':');
            var prefix = colon < 0 ? "" : tag[..colon];
            var local = colon < 0 ? tag : tag[(colon + 1)..];
            if (local.Contains('.'))
                return null;

            if (!namespaces.TryGetValue(prefix, out var ns))
                return null;

            if (ns == "presentation")
            {
                foreach (var candidate in PresentationNamespaces)
                {
                    var full = candidate + "." + local;
                    if (compilation.GetTypeByMetadataName(full) is not null)
                        return full;
                }

                return "System.Windows.FrameworkElement";
            }

            var named = ns + "." + local;
            return compilation.GetTypeByMetadataName(named) is null ? null : named;
        }

        private void LoadXaml(CSharpCompilation compilation)
        {
            var events = EventNames(compilation);
            var byName = new Dictionary<string, List<INamedTypeSymbol>>(StringComparer.Ordinal);
            foreach (var type in _types)
            {
                if (!byName.TryGetValue(type.Name, out var list))
                {
                    list = new List<INamedTypeSymbol>();
                    byName.Add(type.Name, list);
                }

                list.Add(type);
            }

            foreach (var file in SourceFiles("*.xaml"))
            {
                var text = File.ReadAllText(file);
                var classMatch = ClassPattern.Match(text);
                if (!classMatch.Success)
                    continue;

                var type = compilation.GetTypeByMetadataName(classMatch.Groups[1].Value)?.OriginalDefinition;
                if (type is null || !_typeSet.Contains(type))
                    continue;

                if (!_xaml.TryGetValue(type, out var use))
                {
                    use = new XamlUse();
                    _xaml.Add(type, use);
                }

                var declared = RelativePath(type);
                if (declared is not null)
                {
                    if (!_markupNames.TryGetValue(declared, out var markup))
                    {
                        markup = new HashSet<string>(StringComparer.Ordinal);
                        _markupNames.Add(declared, markup);
                    }

                    foreach (Match path in DisplayPathPattern.Matches(text))
                        markup.Add(path.Groups[1].Value);
                    foreach (Match path in BindingPathPattern.Matches(text))
                        markup.Add(path.Groups[1].Value);
                }

                foreach (Match element in ElementPattern.Matches(text))
                {
                    var name = element.Groups[1].Value;
                    if (!byName.TryGetValue(name, out var matches))
                        continue;

                    foreach (var match in matches)
                    {
                        var constructor = ParameterlessConstructor(match);
                        if (constructor is not null)
                            use.ElementConstructors.Add(constructor);
                    }
                }

                foreach (Match attribute in AttributePattern.Matches(text))
                {
                    var localName = LocalName(attribute.Groups[1].Value);
                    if (!events.Contains(localName))
                        continue;

                    var handler = Handler(type, attribute.Groups[2].Value);
                    if (handler is not null)
                        use.Handlers.Add(handler);
                }
            }
        }

        private IMethodSymbol? Handler(INamedTypeSymbol type, string name)
        {
            IMethodSymbol? empty = null;
            for (var current = type; current is not null && _typeSet.Contains(current.OriginalDefinition); current = current.BaseType)
            {
                foreach (var member in current.GetMembers(name))
                {
                    if (member is not IMethodSymbol method || method.MethodKind != MethodKind.Ordinary || !method.ReturnsVoid)
                        continue;

                    if (method.Parameters.Length == 2 && IsEventArgs(method.Parameters[1].Type))
                        return method;

                    if (method.Parameters.Length == 0)
                        empty ??= method;
                }
            }

            return empty;
        }

        private static bool IsEventArgs(ITypeSymbol type)
        {
            for (var current = type; current is not null; current = current.BaseType)
            {
                if (current.Name == "EventArgs")
                    return true;
            }

            return type.Name.EndsWith("EventArgs", StringComparison.Ordinal);
        }

        private static IMethodSymbol? ParameterlessConstructor(INamedTypeSymbol type)
        {
            foreach (var constructor in type.InstanceConstructors)
            {
                if (constructor.Parameters.Length == 0
                    && constructor.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public)
                    return constructor;
            }

            return null;
        }

        private IEnumerable<string> SourceFiles(string pattern)
        {
            if (!Directory.Exists(_src))
                yield break;

            var files = Directory.EnumerateFiles(_src, pattern, SearchOption.AllDirectories)
                .Where(file => !IsSkipped(file))
                .ToArray();
            Array.Sort(files, StringComparer.Ordinal);
            foreach (var file in files)
                yield return file;
        }

        private string? RelativePath(ISymbol symbol)
        {
            string? fallback = null;
            foreach (var reference in symbol.DeclaringSyntaxReferences.OrderBy(item => item.SyntaxTree.FilePath, StringComparer.Ordinal))
            {
                var path = reference.SyntaxTree.FilePath;
                if (!IsSrc(path))
                    continue;

                var relative = Path.GetRelativePath(_repo, path).Replace('\\', '/');
                if (reference.GetSyntax() is BaseMethodDeclarationSyntax method
                    && method.Body is null
                    && method.ExpressionBody is null)
                {
                    fallback ??= relative;
                    continue;
                }

                return relative;
            }

            return fallback;
        }

        private bool IsSrc(string? path)
        {
            if (string.IsNullOrEmpty(path) || IsSkipped(path))
                return false;

            var full = Path.GetFullPath(path);
            return full.StartsWith(_src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private string ImplicitUsings(string file)
        {
            var editor = file.Contains(
                Path.DirectorySeparatorChar + "Workbench.Editor" + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
            if (editor)
            {
                return """
                    using System;
                    using System.Collections.Generic;
                    using System.Linq;
                    using System.Threading;
                    using System.Threading.Tasks;

                    """;
            }

            return """
                using System;
                using System.Collections.Generic;
                using System.IO;
                using System.Linq;
                using System.Net.Http;
                using System.Threading;
                using System.Threading.Tasks;

                """;
        }

        private static bool IsSkipped(string path)
        {
            var parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            foreach (var part in parts)
            {
                if (part.Equals("bin", StringComparison.OrdinalIgnoreCase)
                    || part.Equals("obj", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool HasSource(INamedTypeSymbol type)
        {
            foreach (var reference in type.DeclaringSyntaxReferences)
            {
                if (!string.IsNullOrEmpty(reference.SyntaxTree.FilePath) && !IsSkipped(reference.SyntaxTree.FilePath))
                    return true;
            }

            return false;
        }

        private static bool HasExplicitInitializer(IMethodSymbol constructor)
        {
            foreach (var reference in constructor.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is ConstructorDeclarationSyntax declaration && declaration.Initializer is not null)
                    return true;
            }

            return false;
        }

        private static bool IsReportedMethod(IMethodSymbol method)
        {
            if (IsCompilerGenerated(method) || method.AssociatedSymbol is not null)
                return false;

            return method.MethodKind is MethodKind.Ordinary
                or MethodKind.Constructor
                or MethodKind.Destructor
                or MethodKind.ExplicitInterfaceImplementation
                or MethodKind.UserDefinedOperator
                or MethodKind.Conversion;
        }

        private static bool IsCompilerGenerated(ISymbol symbol)
        {
            if (symbol.IsImplicitlyDeclared || symbol.Name.Contains('<'))
                return true;

            foreach (var attribute in symbol.GetAttributes())
            {
                if (attribute.AttributeClass?.Name == "CompilerGeneratedAttribute")
                    return true;
            }

            return false;
        }

        private static bool IsEntry(IMethodSymbol method)
        {
            if (method.MethodKind != MethodKind.Ordinary || !method.IsStatic || method.Name != "Main")
                return false;

            if (method.Parameters.Length > 1)
                return false;

            if (method.Parameters.Length == 1)
            {
                var parameter = method.Parameters[0].Type;
                var isString = parameter.SpecialType == SpecialType.System_String;
                var isStringArray = parameter is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String };
                if (!isString && !isStringArray)
                    return false;
            }

            return method.ReturnsVoid
                || method.ReturnType.SpecialType == SpecialType.System_Int32
                || method.ReturnType.Name == "Task";
        }

        private static bool IsModuleInitializer(IMethodSymbol method)
        {
            foreach (var attribute in method.GetAttributes())
            {
                if (attribute.AttributeClass?.Name == "ModuleInitializerAttribute")
                    return true;
            }

            return false;
        }

        private static bool IsWindowsApplication(INamedTypeSymbol type)
        {
            for (var current = type; current is not null; current = current.BaseType)
            {
                if (current.Name == "Application" && current.ContainingNamespace.ToDisplayString() == "System.Windows")
                    return true;
            }

            return false;
        }

        private static bool OverridesExternal(IMethodSymbol method)
        {
            return method.IsOverride
                && method.OverriddenMethod is { } overridden
                && overridden.Locations.All(location => !location.IsInSource);
        }

        private static bool OverridesExternal(IPropertySymbol property)
        {
            return property.IsOverride
                && property.OverriddenProperty is { } overridden
                && overridden.Locations.All(location => !location.IsInSource);
        }

        private static bool OverridesChain(IMethodSymbol candidate, ISymbol symbol)
        {
            for (var current = candidate.OverriddenMethod; current is not null; current = current.OverriddenMethod)
            {
                if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, symbol.OriginalDefinition))
                    return true;
            }

            return false;
        }

        private static bool OverridesChain(IPropertySymbol candidate, ISymbol symbol)
        {
            for (var current = candidate.OverriddenProperty; current is not null; current = current.OverriddenProperty)
            {
                if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, symbol.OriginalDefinition))
                    return true;
            }

            return false;
        }

        private static bool IsPureWrite(IOperation operation)
        {
            var parent = operation.Parent;
            while (parent is IConversionOperation or IParenthesizedOperation)
                parent = parent.Parent;

            if (parent is IArgumentOperation argument && argument.Parameter?.RefKind == RefKind.Out)
                return ReferenceEquals(Unwrap(argument.Value), operation);

            if (parent is not ISimpleAssignmentOperation assignment)
                return false;

            return ReferenceEquals(Unwrap(assignment.Target), operation);
        }

        private static IOperation Unwrap(IOperation operation)
        {
            while (true)
            {
                if (operation is IConversionOperation conversion)
                    operation = conversion.Operand;
                else if (operation is IParenthesizedOperation parenthesized)
                    operation = parenthesized.Operand;
                else
                    return operation;
            }
        }

        private static bool IsSyntaxPureWrite(SyntaxNode node)
        {
            var target = node;
            if (node.Parent is MemberAccessExpressionSyntax member && member.Name == node)
                target = member;

            return target.Parent is AssignmentExpressionSyntax assignment
                && assignment.Left == target
                && assignment.Kind() == SyntaxKind.SimpleAssignmentExpression;
        }

        private static string LocalName(string qualified)
        {
            var dot = qualified.LastIndexOf('.');
            var colon = qualified.LastIndexOf(':');
            var split = Math.Max(dot, colon);
            return split < 0 ? qualified : qualified[(split + 1)..];
        }

        private static HashSet<string> EventNames(Compilation compilation)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            CollectEvents(compilation.GlobalNamespace, names, include: false);
            return names;
        }

        private static void CollectEvents(INamespaceSymbol space, HashSet<string> names, bool include)
        {
            var display = space.ToDisplayString();
            var here = include
                || display.Equals("System.Windows", StringComparison.Ordinal)
                || display.StartsWith("System.Windows.", StringComparison.Ordinal)
                || display.Equals("Workbench", StringComparison.Ordinal)
                || display.StartsWith("Workbench.", StringComparison.Ordinal);
            if (here)
            {
                foreach (var type in space.GetTypeMembers())
                    CollectTypeEvents(type, names);
            }

            foreach (var child in space.GetNamespaceMembers())
                CollectEvents(child, names, here && display.StartsWith("System.Windows", StringComparison.Ordinal));
        }

        private static void CollectTypeEvents(INamedTypeSymbol type, HashSet<string> names)
        {
            foreach (var member in type.GetMembers())
            {
                if (member is IEventSymbol)
                    names.Add(member.Name);
                else if (member is INamedTypeSymbol nested)
                    CollectTypeEvents(nested, names);
            }
        }

        private static List<MetadataReference> Metadata()
        {
            var references = new List<MetadataReference>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string path)
            {
                var name = Path.GetFileName(path);
                if (name.Equals("Metrics.dll", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("Workbench.", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase)
                    || !seen.Add(name))
                    return;

                try
                {
                    references.Add(MetadataReference.CreateFromFile(path));
                }
                catch (Exception error) when (error is BadImageFormatException or IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException)
                {
                }
            }

            if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string trusted)
            {
                foreach (var path in trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
                    Add(path);
            }

            if (Directory.Exists(AppContext.BaseDirectory))
            {
                foreach (var path in Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll"))
                    Add(path);
            }

            return references;
        }

        private static void Add<TKey>(Dictionary<TKey, HashSet<ISymbol>> map, TKey key, ISymbol value)
            where TKey : ISymbol
        {
            key = (TKey)key.OriginalDefinition;
            value = value.OriginalDefinition;
            if (!map.TryGetValue(key, out var set))
            {
                set = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
                map.Add(key, set);
            }

            set.Add(value);
        }

        private sealed class XamlUse
        {
            public List<IMethodSymbol> Handlers { get; } = new();

            public List<IMethodSymbol> ElementConstructors { get; } = new();
        }
    }
}
