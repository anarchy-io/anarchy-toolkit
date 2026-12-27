using Anarchy.Toolkit.Testing.Fixture;
using Anarchy.Toolkit.Testing.Fixture.Exceptions;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Fixture;

public class EntityFixtureBaseTest
{
    private sealed class DummySpanEntity
    {
        public DummySpanEntity(ReadOnlySpan<char> name, int quantity)
        {
            Name = $"span:{name}";
            Quantity = quantity;
        }

        public DummySpanEntity(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public int Quantity { get; }
    }

    private sealed class DummyFailingEntity
    {
        public DummyFailingEntity(string name, int quantity)
        {
            throw new InvalidOperationException($"cannot build {name} {quantity}");
        }

        public DummyFailingEntity(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    private sealed class DummySpanEntityFixture : EntityFixtureBase<DummySpanEntity>
    {
        public List<FixtureConstructorException> Failures { get; } = [];

        protected override DummySpanEntity BuildDefaultFixture() => new("default");

        protected override void OnConstructorFailed(FixtureConstructorException failure) => Failures.Add(failure);
    }

    private sealed class DummyFailingEntityFixture : EntityFixtureBase<DummyFailingEntity>
    {
        public List<FixtureConstructorException> Failures { get; } = [];

        protected override DummyFailingEntity BuildDefaultFixture() => new("default");

        protected override void OnConstructorFailed(FixtureConstructorException failure) => Failures.Add(failure);
    }

    [Fact]
    public void Build_WhenAConstructorTakesASpan_BuildsThroughTheNextOne()
    {
        var fixture = new DummySpanEntityFixture();

        var entity = fixture.Build(new { Name = "custom" });

        entity.Name.Should().Be("custom");
        fixture.Failures.Should().BeEmpty("the constructor is skipped, not tried");
    }

    [Fact]
    public void Build_WhenAConstructorFails_ReportsItsSignatureAndTriesTheNextOne()
    {
        var fixture = new DummyFailingEntityFixture();

        var entity = fixture.Build(new { Name = "custom" });

        entity.Name.Should().Be("custom");
        var failure = fixture.Failures.Should().ContainSingle().Which;
        failure.Message.Should().Contain("DummyFailingEntity(System.String name, System.Int32 quantity)")
            .And.Contain("cannot build custom 0");
        failure.InnerException.Should().BeOfType<InvalidOperationException>();
    }
}
