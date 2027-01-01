using System.Globalization;
using System.Text;
using System.Threading;

namespace Shalimar.SourceGenerator;

/// <summary>Only this layer translates wire type nodes into TypeScript syntax.</summary>
internal sealed class TypeScriptWireEmitter(CancellationToken cancellationToken)
{
    public string Emit(WireType type)
    {
        var result = new StringBuilder();
        Append(result, type);
        return result.ToString();
    }
    public string Emit(WireDeclaration declaration) => declaration.IsInterface
        ? "export interface " + declaration.Name + " " + Emit(declaration.Type)
        : "export type " + declaration.Name + " = " + Emit(declaration.Type) + ";";

    private void Append(StringBuilder result, WireType type)
    {
        cancellationToken.ThrowIfCancellationRequested();
        switch (type)
        {
            case WireAtom atom: result.Append(atom.Spelling); break;
            case WireReference reference: result.Append(reference.Name); break;
            case WireLiteral literal:
                result.Append(literal.Value is string text ? TypeContractCompiler.Quote(text, cancellationToken) : Convert.ToString(literal.Value, CultureInfo.InvariantCulture)); break;
            case WireArray array: result.Append("Array<"); Append(result, array.Element); result.Append('>'); break;
            case WireMap map: result.Append("Record<string, "); Append(result, map.Value); result.Append('>'); break;
            case WireUnion union:
                for (var i = 0; i < union.Values.Count; i++) { if (i != 0) result.Append(" | "); Append(result, union.Values[i]); }
                break;
            case WireIntersection intersection:
                result.Append('('); Append(result, intersection.Left); result.Append(" & "); Append(result, intersection.Right); result.Append(')'); break;
            case WireObject body:
                result.Append("{\n");
                foreach (var property in body.Properties)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    result.Append("    ").Append(TypeContractCompiler.Quote(property.Name, cancellationToken)).Append(property.Optional ? "?: " : ": ");
                    Append(result, property.Type); result.AppendLine(";");
                }
                if (body.IndexValue != null) { result.Append("    [key: string]: "); Append(result, body.IndexValue); result.AppendLine(";"); }
                result.Append('}'); break;
            default: throw new InvalidOperationException("Unknown wire type node.");
        }
    }
}
