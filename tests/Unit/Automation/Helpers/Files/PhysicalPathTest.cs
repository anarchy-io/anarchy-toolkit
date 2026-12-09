using Anarchy.Toolkit.Automation.Helpers.Files;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Helpers.Files;

public sealed class PhysicalPathTest
{
    [Fact]
    public void Resolve_GivenPathWithoutLinks_ReturnsTheFullPath()
    {
        var temp = Directory.CreateTempSubdirectory("anarchy-physical-path-").FullName;
        try
        {
            var physicalTemp = PhysicalPath.Resolve(temp);
            var nested = Directory.CreateDirectory(Path.Combine(physicalTemp, "a", "b")).FullName;

            PhysicalPath.Resolve(Path.Combine(nested, "..", "b")).Should().Be(nested);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void Resolve_GivenLinkedDirectoryAndMissingTail_ResolvesTheLinkAndKeepsTheTail()
    {
        var temp = Directory.CreateTempSubdirectory("anarchy-physical-path-").FullName;
        try
        {
            var real = Directory.CreateDirectory(Path.Combine(temp, "real")).FullName;
            var link = Path.Combine(temp, "link");
            var chained = Path.Combine(temp, "chained");
            try
            {
                Directory.CreateSymbolicLink(link, real);
                Directory.CreateSymbolicLink(chained, link);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                Assert.Skip("Symbolic links cannot be created here: " + exception.Message);
            }

            var expected = Path.Combine(PhysicalPath.Resolve(real), "missing", "file.txt");
            PhysicalPath.Resolve(Path.Combine(link, "missing", "file.txt")).Should().Be(expected);
            PhysicalPath.Resolve(Path.Combine(chained, "missing", "file.txt")).Should().Be(expected);
            PhysicalPath.Resolve(link).Should().Be(PhysicalPath.Resolve(real));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }
}
