using Anarchy.Toolkit.Testing.Fixture;
using Anarchy.Toolkit.Testing.Fixture.Exceptions;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Fixture;

public class EntityFixtureBaseTest
{
    private sealed class DummyMutableEntity
    {
        public string? Name { get; set; }
        public int Quantity { get; init; }
        public string Label => $"{Name}: {Quantity}";
        public string Category { get; } = "standard";
        public int this[int index] { get => index; set => throw new InvalidOperationException(); }
        public static string Shared { get => "shared"; set => throw new InvalidOperationException(); }
    }

    private sealed class DummyMutableEntityFixture : EntityFixtureBase<DummyMutableEntity>
    {
        protected override DummyMutableEntity BuildDefaultFixture() => new() { Name = "default", Quantity = 3 };
    }

    [Fact]
    public void Build_WithComputedReadOnlyStaticAndIndexedProperties_AppliesWritableOverrides()
    {
        var fixture = new DummyMutableEntityFixture();

        var entity = fixture.Build(new { Name = "custom", Quantitty = 7, Category = "ignored" });

        entity.Label.Should().Be("custom: 3");
        entity.Category.Should().Be("standard");
    }

    [Theory]
    [InlineData(false, "default")]
    [InlineData(true, null)]
    public void Build_WithNullOverride_RespectsNullPolicy(bool overrideWithNulls, string? expected)
    {
        var entity = new DummyMutableEntityFixture().Build(new { Name = (string?)null, Quantity = 8 }, overrideWithNulls);

        entity.Name.Should().Be(expected);
        entity.Quantity.Should().Be(8);
    }

    private sealed record DummyRecord(string Name, int Quantity);

    private sealed class DummyRecordFixture : EntityFixtureBase<DummyRecord>
    {
        protected override DummyRecord BuildDefaultFixture() => new("default", 3);
    }

    [Fact]
    public void Build_WithPositionalRecord_UsesCaseInsensitiveConstructorArguments()
    {
        var entity = new DummyRecordFixture().Build(new { name = "custom" });

        entity.Should().Be(new DummyRecord("custom", 3));
    }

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
