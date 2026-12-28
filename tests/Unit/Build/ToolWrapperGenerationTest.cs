using Anarchy.Toolkit.Build;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Build;

public class ToolWrapperGenerationTest
{
    [Fact]
    public void Replace_WhenGenerationThrows_KeepsThePreviousWrappers()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var destination = root.CreateSubdirectory("Tool").FullName;
            var original = Path.Combine(destination, "Old.Generated.cs");
            File.WriteAllText(original, "previous source");

            Action replace = () => ToolWrapperGeneration.Replace(destination, Path.Combine(root.FullName, "obj"), staging => {
                File.WriteAllText(Path.Combine(staging, "New.Generated.cs"), "partial source");
                throw new InvalidOperationException("Invalid tool specification");
            });

            replace.Should().Throw<InvalidOperationException>().WithMessage("Invalid tool specification");
            Directory.GetFiles(destination).Should().Equal(original);
            File.ReadAllText(original).Should().Be("previous source");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void Replace_WhenGenerationCompletes_ReplacesTheEntirePreviousSet()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var destination = root.CreateSubdirectory("Tool").FullName;
            File.WriteAllText(Path.Combine(destination, "Old.Generated.cs"), "previous source");

            ToolWrapperGeneration.Replace(destination, Path.Combine(root.FullName, "obj"), staging =>
                File.WriteAllText(Path.Combine(staging, "New.Generated.cs"), "replacement source"));

            var replacement = Path.Combine(destination, "New.Generated.cs");
            Directory.GetFiles(destination).Should().Equal(replacement);
            File.ReadAllText(replacement).Should().Be("replacement source");
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
