using Anarchy.Toolkit.Runtime.Web.Aws.Helpers.Amazon.Lambda;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http.Features;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Aws.Helpers.Amazon.Lambda;

public class AspNetCoreServerHelperTest
{
    [Theory]
    [InlineData("/DEV/orders", "/dev/", "/orders")]
    [InlineData("/dev", "dev", "/")]
    [InlineData("/dev/", "dev", "/")]
    [InlineData("/devices/list", "dev", "/devices/list")]
    [InlineData("/dev/apiary", "dev/api", "/dev/apiary")]
    [InlineData("/dev/api/v1", "dev/api", "/v1")]
    [InlineData("/dev", " ", "/dev")]
    [InlineData("/dev", "/", "/dev")]
    public void StripLeadingStagePrefix_OnlyStripsCompleteLeadingSegments(string path, string prefix, string expected)
    {
        var request = new HttpRequestFeature { Path = path };

        AspNetCoreServerHelper.StripLeadingStagePrefix(request, prefix);

        request.Path.Should().Be(expected);
    }

    [Fact]
    public void StripLeadingPathPrefix_KeepsTheOriginalTextualMatch()
    {
        var path = new HttpRequestFeature { Path = "/devices/list" };
        var slash = new HttpRequestFeature { Path = "/dev" };
        Action<IHttpRequestFeature, string> strip = AspNetCoreServerHelper.StripLeadingPathPrefix;

        strip(path, "/DEV/");
        strip(slash, "/");

        path.Path.Should().Be("ices/list");
        slash.Path.Should().Be("dev");
    }
}
