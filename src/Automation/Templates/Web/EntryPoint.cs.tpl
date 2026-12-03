using {{Namespace}}.Composition;
using Anarchy.Toolkit.Runtime.Web;
{{Usings}}
namespace {{Namespace}};

/// <summary>
/// The process entry point: the local web host, or the container web host when <c>RUNTIME_HOST</c> is <c>container</c>.
/// </summary>
/// <remarks>
/// Keep host selection here and Toolkit/application service registration in Startup. The Run overload also accepts
/// host-builder callbacks for host-specific configuration; the generated defaults need no additional registrations.
/// </remarks>
public static class EntryPoint
{
    public static void Main(string[] args) => {{Run}};
}
