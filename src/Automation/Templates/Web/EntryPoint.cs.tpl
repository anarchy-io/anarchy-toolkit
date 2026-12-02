using {{Namespace}}.Composition;
using Anarchy.Toolkit.Runtime.Web;
{{Usings}}
namespace {{Namespace}};

/// <summary>
/// The process entry point: the local web host, or the container web host when <c>RUNTIME_HOST</c> is <c>container</c>.
/// </summary>
public static class EntryPoint
{
    public static void Main(string[] args) => {{Run}};
}
