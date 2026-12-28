using Anarchy.Toolkit.Testing.Automation.Helpers;
using AwesomeAssertions;
using System.Net;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Automation.Helpers;

public sealed class FakeParameterStoreTest
{
    [Fact]
    public async Task Store_AnswersNoParametersAndRecordsTheRequestedPath()
    {
        using var store = new FakeParameterStore();
        using var http = new HttpClient();
        using var content = new StringContent("""{"Path":"/acme/shared"}""", Encoding.UTF8, "application/x-amz-json-1.1");

        using var response = await http.PostAsync(store.Url, content, TestContext.Current.CancellationToken);

        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be("""{"Parameters":[]}""");
        store.Paths.Should().Equal("/acme/shared");
    }

    [Fact]
    public void Constructor_TriesAnotherPortWhenTheChosenOneIsTaken()
    {
        using var first = new FakeParameterStore();
        var ports = new Queue<int>([new Uri(first.Url).Port, FreePorts.Next()]);

        using var second = new FakeParameterStore(ports.Dequeue);

        second.Url.Should().NotBe(first.Url);
        ports.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_FailsAfterABoundedNumberOfTakenPorts()
    {
        using var first = new FakeParameterStore();
        var attempts = 0;

        var create = () => new FakeParameterStore(() => {
            attempts++;
            return new Uri(first.Url).Port;
        });

        create.Should().Throw<HttpListenerException>();
        attempts.Should().Be(5);
    }
}
