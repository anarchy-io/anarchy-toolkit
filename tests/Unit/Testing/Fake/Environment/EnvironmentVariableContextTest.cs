using Anarchy.Toolkit.Testing.Fake.Environment;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Fake.Environment;

public sealed class EnvironmentVariableContextTest
{
    [Fact]
    public void NestedContexts_RestoreEachPreviousProcessValue()
    {
        var name = $"ANARCHY_TEST_{Guid.NewGuid():N}";
        System.Environment.SetEnvironmentVariable(name, "original", EnvironmentVariableTarget.Process);
        try
        {
            using (new EnvironmentVariableContext(name, "outer"))
            {
                System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process).Should().Be("outer");
                using (new EnvironmentVariableContext(name, "inner"))
                {
                    System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process).Should().Be("inner");
                }

                System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process).Should().Be("outer");
            }

            System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process).Should().Be("original");
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(name, null, EnvironmentVariableTarget.Process);
        }
    }

    [Fact]
    public void NullValue_RemovesTheVariableUntilDisposed()
    {
        var name = $"ANARCHY_TEST_{Guid.NewGuid():N}";
        System.Environment.SetEnvironmentVariable(name, "original", EnvironmentVariableTarget.Process);
        try
        {
            using (new EnvironmentVariableContext(name, null))
            {
                System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process).Should().BeNull();
            }

            System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process).Should().Be("original");
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(name, null, EnvironmentVariableTarget.Process);
        }
    }
}
