using Anarchy.Toolkit.Runtime.Web;
using Anarchy.Toolkit.Samples.Ui.Composition;

namespace Anarchy.Toolkit.Samples.Ui;

public static class EntryPointLocal
{
    public static void Main(string[] args) => WebAppEntryPoint.Run<SampleUiStartup>(
        args,
        5100,
        5101);
}
