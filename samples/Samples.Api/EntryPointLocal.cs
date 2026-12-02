using Anarchy.Toolkit.Runtime.Web;
using Anarchy.Toolkit.Samples.Api.Composition;

namespace Anarchy.Toolkit.Samples.Api;

public static class EntryPointLocal
{
    public static void Main(string[] args) => WebAppEntryPoint.Run<SampleApiStartup>(args);
}
