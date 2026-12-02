using Anarchy.Toolkit.Runtime.Web.MockServer;
using Anarchy.Toolkit.Runtime.Web.MockServer.Ui.Extensions.Runtime.Web.MockServer;

namespace {{Namespace}};

public static class EntryPointLocal
{
    public static async Task<int> Main(string[] args) => await MockServerEntryPoint
        .RunAsync(args, server => server
            .AddExpectationsFrom(Path.Combine(AppContext.BaseDirectory, "mocks"))
            .UseUi());
}
