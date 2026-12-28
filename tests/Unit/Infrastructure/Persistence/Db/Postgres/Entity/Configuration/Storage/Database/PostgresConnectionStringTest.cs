using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;
using AwesomeAssertions;
using Npgsql;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;

public class PostgresConnectionStringTest
{
    private static readonly Uri ReaderHost = new("tcp://reader.local");
    private static readonly Uri WriterHost = new("tcp://writer.local");

    private static PostgresConnectionOptions Options(uint? port = null, string password = "secret") => new(
        ReaderHost, WriterHost, "user", password, "orders", "UTC", port, 0);

    [Theory]
    [InlineData(DataStorageInstanceType.Reader)]
    [InlineData(DataStorageInstanceType.Writer)]
    public void Value_UsesHostOfInstanceTypeAndPostgresSettings(DataStorageInstanceType instanceType)
    {
        var value = new PostgresConnectionString(Options()).Value(instanceType);
        var expectedHost = instanceType == DataStorageInstanceType.Reader ? ReaderHost : WriterHost;

        value.Should().StartWith($"Host={expectedHost};Port=5432;Username=user;Password=secret;Database=orders;TimeZone=UTC;CommandTimeout=1;");
        value.Should().Contain("Tcp Keepalive=True");
    }

    [Fact]
    public void Value_PreservesOrdinaryTextAndKeyOrder()
    {
        var options = Options(password: "a=b") with { DbName = "order history" };
        new PostgresConnectionString(options).Value(DataStorageInstanceType.Reader).Should().Be(
            $"Host={ReaderHost};Port=5432;Username=user;Password=a=b;Database=order history;TimeZone=UTC;CommandTimeout=1;"
            + "Timeout=10;Pooling=True;MinPoolSize=1;MaxPoolSize=100;Keepalive=30;Tcp Keepalive=True;"
            + "Connection Idle Lifetime=60;Connection Pruning Interval=10");
    }

    [Theory]
    [InlineData(DataStorageInstanceType.Reader, " user;name ", " p'\";Pooling=false ")]
    [InlineData(DataStorageInstanceType.Writer, "=user", "=secret")]
    public void Value_RoundTripsLiteralSettings(DataStorageInstanceType instanceType, string username, string password)
    {
        var options = Options(password: password) with
        {
            HostReader = new Uri("reader;one", UriKind.Relative),
            HostWriter = new Uri("writer;two", UriKind.Relative),
            Username = username,
            DbName = "orders;\"history\"",
            TimeZone = "UTC;Port=1234"
        };
        var builder = new NpgsqlConnectionStringBuilder(new PostgresConnectionString(options).Value(instanceType));

        builder.Host.Should().Be(instanceType == DataStorageInstanceType.Reader ? "reader;one" : "writer;two");
        builder.Username.Should().Be(options.Username);
        builder.Password.Should().Be(options.Password);
        builder.Database.Should().Be(options.DbName);
        builder.Timezone.Should().Be(options.TimeZone);
        builder.Port.Should().Be(5432);
        builder.Pooling.Should().BeTrue();
    }

    [Fact]
    public void Value_UsesConfiguredPort()
    {
        new PostgresConnectionString(Options(port: 6543)).Value(DataStorageInstanceType.Writer)
            .Should().Contain("Port=6543;");
    }

    [Theory]
    [InlineData(DataStorageInstanceType.Reader)]
    [InlineData(DataStorageInstanceType.Writer)]
    public void Value_UsesDefaultAndConfiguredMaximumPoolSize(DataStorageInstanceType instanceType)
    {
        new NpgsqlConnectionStringBuilder(new PostgresConnectionString(Options()).Value(instanceType))
            .MaxPoolSize.Should().Be(100);
        new NpgsqlConnectionStringBuilder(new PostgresConnectionString(Options() with { MaximumPoolSize = 17 }).Value(instanceType))
            .MaxPoolSize.Should().Be(17);
    }

    [Fact]
    public void Value_WhenPasswordIsEmpty_Throws()
    {
        var act = () => new PostgresConnectionString(Options(password: "")).Value(DataStorageInstanceType.Writer);

        act.Should().Throw<EmptyArgumentException>().WithMessage("*Invalid Postgres connection settings*");
    }
}
