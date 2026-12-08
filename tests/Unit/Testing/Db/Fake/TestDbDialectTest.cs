using Anarchy.Toolkit.Testing.Db.Fake;
using AwesomeAssertions;
using System.Data.Common;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Db.Fake;

public sealed class TestDbDialectTest
{
    [Fact]
    public void Classifiers_UseOnlyDocumentedGenericTestRules()
    {
        TestDbDialect.Name.Should().Be("test");
        TestDbDialect.IsNoData(new InvalidOperationException()).Should().BeFalse();
        TestDbDialect.IsUniqueViolation(new InvalidOperationException()).Should().BeFalse();
        TestDbDialect.IsServerError(new TestDbException()).Should().BeTrue();
        TestDbDialect.IsServerError(new InvalidOperationException()).Should().BeFalse();
        TestDbDialect.IsTransient(new InvalidOperationException()).Should().BeTrue();
        TestDbDialect.IsTransient(new TimeoutException()).Should().BeFalse();
    }

    private sealed class TestDbException : DbException;
}
