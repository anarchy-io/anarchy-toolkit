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

    [Fact]
    public void Resolve_GivenRelativeLinkReachedThroughAnotherLink_ResolvesItFromItsPhysicalDirectory()
    {
        var temp = PhysicalPath.Resolve(Directory.CreateTempSubdirectory("anarchy-physical-path-").FullName);
        try
        {
            var nested = Directory.CreateDirectory(Path.Combine(temp, "real", "nested")).FullName;
            CreateSymlinkOrSkip(Path.Combine(nested, "sibling"), Path.Combine("..", "target"));
            CreateSymlinkOrSkip(Path.Combine(temp, "alias"), nested);
            CreateSymlinkOrSkip(Path.Combine(temp, "link"), Path.Combine("alias", "sibling"));

            PhysicalPath.Resolve(Path.Combine(temp, "link")).Should().Be(Path.Combine(temp, "real", "target"));

            if (!OperatingSystem.IsWindows())
            {
                CreateSymlinkOrSkip(Path.Combine(temp, "parent-link"), Path.Combine("alias", "..", "target"));
                PhysicalPath.Resolve(Path.Combine(temp, "parent-link")).Should().Be(Path.Combine(temp, "real", "target"));
            }
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Theory]
    [InlineData("first/child", "unused")]
    [InlineData("second", "first")]
    public void Resolve_GivenLinksFormingACycle_ThrowsIOException(string firstTarget, string secondTarget)
    {
        var temp = Directory.CreateTempSubdirectory("anarchy-physical-path-").FullName;
        try
        {
            CreateSymlinkOrSkip(Path.Combine(temp, "first"), firstTarget);
            CreateSymlinkOrSkip(Path.Combine(temp, "second"), secondTarget);
            var path = Path.Combine(temp, "first", "file.txt");

            var resolve = () => PhysicalPath.Resolve(path);

            resolve.Should().Throw<IOException>().WithMessage($"*{Path.GetFullPath(path)}*symbolic links*cycle*");
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static void CreateSymlinkOrSkip(string path, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(path, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("Symbolic links cannot be created here: " + exception.Message);
        }
    }
}
