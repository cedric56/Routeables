using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace Routeables.Generated;

/// <summary>
/// ROUT501: <c>GoToAsync("/monkies")</c> where no route known to the build has that address. A typo in a route string fails only
/// when the line runs; this reports it at build time. The routes known are the <c>[Routeable]</c> paths of the project and of the
/// projects it references, the <c>route</c> given to <c>RegisterRoute</c>, and the strings given as <c>route:</c> or assigned to a
/// <c>Route</c> property (menu entries). Reported as information, and not at all when a route is registered from a string the build
/// cannot read, or when no route is known (a library that is called with the routes of another project).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RouteLiteralAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "ROUT501";

    private static readonly DiagnosticDescriptor Unknown = new DiagnosticDescriptor(
        DiagnosticId,
        "Route matches no known route",
        "No route known to this project matches '{0}'. Check the spelling against the [Routeable] paths and RegisterRoute calls, or ignore this message if the route is registered elsewhere.",
        "Routeables",
        DiagnosticSeverity.Info,
        isEnabledByDefault: true, helpLinkUri: "https://cedric56.github.io/Routeables/guides/diagnostics.html#rout501",
        customTags: new[] { WellKnownDiagnosticTags.CompilationEnd }); // reported by the compilation end action, once every literal is known

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Unknown);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    /// <summary>What one compilation has collected so far: the routes known, the literals to check, and whether a route was registered from a string the build cannot read.</summary>
    private sealed class Findings
    {
        public ConcurrentBag<string> Templates { get; } = new ConcurrentBag<string>();
        public ConcurrentBag<(string Route, Location Where)> Calls { get; } = new ConcurrentBag<(string Route, Location Where)>();
        public volatile bool Unreadable;
    }

    private static void Start(CompilationStartAnalysisContext start)
    {
        var routeable = start.Compilation.GetTypeByMetadataName("Routeables.Abstraction.RouteableAttribute");
        var router = start.Compilation.GetTypeByMetadataName("Routeables.Abstraction.Routing.IRouter");
        if (routeable is null || router is null)
            return;
        var extensions = start.Compilation.GetTypeByMetadataName("Routeables.Abstraction.Routing.RouterExtensions");

        var findings = new Findings();
        foreach (var template in AttributeTemplates(start.Compilation.GlobalNamespace, routeable))
            findings.Templates.Add(template);

        start.RegisterOperationAction(ctx => OnInvocation(ctx, findings, router, extensions), OperationKind.Invocation);
        start.RegisterOperationAction(ctx => OnObjectCreation(ctx, findings), OperationKind.ObjectCreation);
        start.RegisterOperationAction(ctx => OnAssignment(ctx, findings), OperationKind.SimpleAssignment);
        start.RegisterSyntaxNodeAction(ctx => OnPropertyDeclaration(ctx, findings), SyntaxKind.PropertyDeclaration);
        start.RegisterCompilationEndAction(ctx => Report(ctx, findings));
    }

    private static void OnInvocation(OperationAnalysisContext ctx, Findings findings, INamedTypeSymbol router, INamedTypeSymbol? extensions)
    {
        var invocation = (IInvocationOperation)ctx.Operation;
        var method = invocation.TargetMethod;

        if (method.Name == "GoToAsync")
        {
            // Only the router's own method: another library's GoToAsync(string url) is not a route of this application.
            var owner = method.ContainingType;
            if (!SymbolEqualityComparer.Default.Equals(owner, router)
                && !SymbolEqualityComparer.Default.Equals(owner, extensions)
                && !owner.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, router)))
                return;
            if (Argument(invocation, "template") is not null)
                return; // the route to go to is given by the template
            // The address is the parameter "route" of the GoToAsync that are not generic (the "route" of GoToAsync<TViewModel> is something else:
            // the name a view model is registered under). "url" is the name it had before 3.0, for an application on an older Routeables.Abstraction.
            var address = method.IsGenericMethod ? null : Argument(invocation, "route") ?? Argument(invocation, "url");
            if (address is { } route && route.Value.ConstantValue is { HasValue: true, Value: string text })
                findings.Calls.Add((text, invocation.Syntax.GetLocation()));
            return;
        }

        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter?.Name != "route")
                continue;
            if (argument.Value.ConstantValue is { HasValue: true, Value: string route })
                findings.Templates.Add(route);
            else if (method.Name == "RegisterRoute" && !argument.IsImplicit)
                findings.Unreadable = true; // registered from a string only known at run time
        }
    }

    private static void OnObjectCreation(OperationAnalysisContext ctx, Findings findings)
    {
        var creation = (IObjectCreationOperation)ctx.Operation;
        foreach (var argument in creation.Arguments)
            if (argument.Parameter?.Name == "route" && argument.Value.ConstantValue is { HasValue: true, Value: string route })
                findings.Templates.Add(route);
    }

    private static void OnAssignment(OperationAnalysisContext ctx, Findings findings)
    {
        var assignment = (ISimpleAssignmentOperation)ctx.Operation;
        if (assignment.Target is IPropertyReferenceOperation { Property.Name: "Route" }
            && assignment.Value.ConstantValue is { HasValue: true, Value: string route })
            findings.Templates.Add(route);
    }

    private static void OnPropertyDeclaration(SyntaxNodeAnalysisContext ctx, Findings findings)
    {
        var property = (PropertyDeclarationSyntax)ctx.Node;
        if (property.Identifier.ValueText != "Route")
            return;
        var value = property.ExpressionBody?.Expression ?? property.Initializer?.Value;
        if (value is not null && ctx.SemanticModel.GetConstantValue(value).Value is string route)
            findings.Templates.Add(route);
    }

    private static void Report(CompilationAnalysisContext ctx, Findings findings)
    {
        if (findings.Unreadable || findings.Templates.IsEmpty)
            return;

        var known = findings.Templates.ToArray();
        foreach (var (route, where) in findings.Calls)
        {
            if (!IsChecked(route, out var address) || known.Any(t => Matches(t, address)))
                continue;
            ctx.ReportDiagnostic(Diagnostic.Create(Unknown, where, route));
        }
    }

    private static IArgumentOperation? Argument(IInvocationOperation invocation, string name)
        => invocation.Arguments.FirstOrDefault(a => a.Parameter?.Name == name && !a.IsImplicit);

    private static IEnumerable<string> AttributeTemplates(INamespaceSymbol ns, INamedTypeSymbol attribute)
    {
        foreach (var type in ns.GetTypeMembers())
            foreach (var found in FromType(type, attribute))
                yield return found;
        foreach (var child in ns.GetNamespaceMembers())
            foreach (var found in AttributeTemplates(child, attribute))
                yield return found;
    }

    private static IEnumerable<string> FromType(INamedTypeSymbol type, INamedTypeSymbol attribute)
    {
        foreach (var data in type.GetAttributes())
            if (SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute)
                && data.ConstructorArguments.Length > 0 && data.ConstructorArguments[0].Value is string path)
                yield return path;
        foreach (var nested in type.GetTypeMembers())
            foreach (var found in FromType(nested, attribute))
                yield return found;
    }

    // "-" and "-/orders" are qualifiers; a web address or a deep link is not a route of this application.
    private static bool IsChecked(string route, out string address)
    {
        address = route.Trim();
        if (address == "-") return false;
        if (address.StartsWith("-/", StringComparison.Ordinal)) address = address.Substring(1);
        if (address.Contains("://")) return false;
        address = Normal(address);
        return address.Length > 0;
    }

    private static string Normal(string route)
    {
        // The fragment is for the browser, never for the route.
        var hash = route.IndexOf('#');
        if (hash >= 0)
            route = route.Substring(0, hash);

        // The query starts where RouteAddress finds it (the rule is shared: AddressRules).
        var at = Routeables.Shared.AddressRules.QueryStart(route);
        if (at >= 0)
            route = route.Substring(0, at);
        return route.Trim('/');
    }

    // "my%20page" is the segment "my page", as the parser reads it.
    private static string Unescaped(string segment)
    {
        try { return Uri.UnescapeDataString(segment); }
        catch (UriFormatException) { return segment; }
    }

    /// <summary>Whether <paramref name="address"/> (already normalised) fits <paramref name="template"/>: literals compared without case, a placeholder takes one segment, <c>{**x}</c> the rest, <c>{x?}</c> may be missing.</summary>
    internal static bool Matches(string template, string address)
    {
        var t = Normal(template).Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        var a = address.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        var i = 0;
        for (var s = 0; s < t.Length; s++)
        {
            var segment = t[s];
            var placeholder = segment.Length > 1 && segment[0] == '{' && segment[segment.Length - 1] == '}';
            if (placeholder && segment.StartsWith("{**", StringComparison.Ordinal))
                return true;
            if (i >= a.Length)
                return placeholder && (segment.EndsWith("?}", StringComparison.Ordinal) || segment.StartsWith("{**", StringComparison.Ordinal))
                       && t.Skip(s).All(x => x.EndsWith("?}", StringComparison.Ordinal) || x.StartsWith("{**", StringComparison.Ordinal));
            if (!placeholder && !string.Equals(Unescaped(segment), Unescaped(a[i]), StringComparison.OrdinalIgnoreCase))
                return false;
            i++;
        }
        return i == a.Length;
    }
}
