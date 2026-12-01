using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Endpoints;
using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Health.Service.Health;
using Anarchy.Toolkit.Core.Health.Status;
using AwesomeAssertions;
using System.Text;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Tests.Unit.Core.Health.Endpoints;

public class DefaultHealthResponseWriterTest
{
    private static readonly DateTimeOffset TestedAt = new(2017, 4, 7, 16, 42, 23, 123, TimeSpan.Zero);

    private static HealthCheckReport Report() => new(
        TimeSpan.FromSeconds(2),
        [
            new HealthCheckOutcome("db", HealthCheckResult.Failed.ToDescription(), TestedAt,
                TimeSpan.FromMilliseconds(1250),
                new ExceptionReport(new InvalidOperationException("boom", new TimeoutException("slow")))),
            new HealthCheckOutcome("queue", HealthCheckResult.Passed.ToDescription(), TestedAt,
                TimeSpan.FromMilliseconds(5)),
        ]);

    private static HealthResponseContext Context(bool exposeDetails) => new(exposeDetails, new HealthEndpointOptions());

    private static async Task<(int Status, string Body)> WriteAsync(Func<Stream, Task<int>> write)
    {
        using var body = new MemoryStream();
        var status = await write(body);

        return (status, Encoding.UTF8.GetString(body.ToArray()));
    }

    [Fact]
    public async Task WriteReportAsync_WithDetails_MatchesTheSnapshotAndAnswers500OnFailure()
    {
        var sut = new DefaultHealthResponseWriter();

        var (status, body) = await WriteAsync(stream =>
            sut.WriteReportAsync(stream, Report(), Context(true), TestContext.Current.CancellationToken));

        status.Should().Be(500);
        sut.ContentType.Should().Be("application/json");
        body.Should().Be(
            "{\"Passed\":false,\"Duration\":\"00:00:02\",\"Tests\":[" +
            "{\"Name\":\"db\",\"Result\":\"failed\",\"TestedAt\":\"2017-04-07T16:42:23.123Z\",\"Duration\":\"00:00:01.2500000\"," +
            "\"Problem\":{\"FinalException\":\"boom\",\"OriginalException\":\"slow\",\"Stack\":[" +
            "\"[System.InvalidOperationException] boom\",\"[System.TimeoutException] slow\"]}}," +
            "{\"Name\":\"queue\",\"Result\":\"passed\",\"TestedAt\":\"2017-04-07T16:42:23.123Z\",\"Duration\":\"00:00:00.0050000\"," +
            "\"Problem\":null}]}");
    }

    [Fact]
    public async Task WriteReportAsync_WithoutDetails_HidesOnlyTheExceptionText()
    {
        var sut = new DefaultHealthResponseWriter();

        var (status, body) = await WriteAsync(stream =>
            sut.WriteReportAsync(stream, Report(), Context(false), TestContext.Current.CancellationToken));

        status.Should().Be(500);
        body.Should().Be(
            "{\"Passed\":false,\"Duration\":\"00:00:02\",\"Tests\":[" +
            "{\"Name\":\"db\",\"Result\":\"failed\",\"TestedAt\":\"2017-04-07T16:42:23.123Z\",\"Duration\":\"00:00:01.2500000\"," +
            "\"Problem\":null}," +
            "{\"Name\":\"queue\",\"Result\":\"passed\",\"TestedAt\":\"2017-04-07T16:42:23.123Z\",\"Duration\":\"00:00:00.0050000\"," +
            "\"Problem\":null}]}");
    }

    [Fact]
    public async Task WriteReportAsync_WhenEveryCheckPasses_Answers200()
    {
        var report = new HealthCheckReport(TimeSpan.Zero, []);

        var (status, body) = await WriteAsync(stream => new DefaultHealthResponseWriter()
            .WriteReportAsync(stream, report, Context(false), TestContext.Current.CancellationToken));

        status.Should().Be(200);
        body.Should().Be("{\"Passed\":true,\"Duration\":\"00:00:00\",\"Tests\":[]}");
    }

    [Fact]
    public async Task WriteInstanceAsync_AnswersHealthy()
    {
        var (status, body) = await WriteAsync(stream => new DefaultHealthResponseWriter()
            .WriteInstanceAsync(stream, Context(false), TestContext.Current.CancellationToken));

        status.Should().Be(200);
        body.Should().Be("{\"status\":\"healthy\"}");
    }

    [Fact]
    public async Task WriteStatusAsync_WritesTheSnakeCaseStatusContract()
    {
        var information = ApplicationInformation.WithCustomMetadata(new StubMetadata(),
            new DateTimeOffset(2017, 4, 10, 14, 53, 23, TimeSpan.FromHours(2)));
        information.Clock = () => new DateTimeOffset(2017, 4, 10, 14, 59, 12, TimeSpan.FromHours(2));

        var (status, body) = await WriteAsync(stream => new DefaultHealthResponseWriter()
            .WriteStatusAsync(stream, information, Context(false), TestContext.Current.CancellationToken));

        status.Should().Be(200);
        var json = JsonNode.Parse(body)!;
        json.AsObject().Select(property => property.Key).Should().Equal(
            "artifact_id", "build_number", "build_machine", "built_by", "built_when", "current_time", "git_sha1",
            "machine_name", "runbook_uri", "up_duration", "up_since", "version", "operating_system",
            "runtime_version", "target_framework");
        json["artifact_id"]!.GetValue<string>().Should().Be("app");
        json["up_duration"]!.GetValue<int>().Should().Be(349);
        json["git_sha1"]!.GetValue<string>().Should().Be("sha");
    }

    private sealed class StubMetadata : IBuildMetadata
    {
        public string ApplicationName => "app";
        public string ApplicationVersion => "1.2.3";
        public string? TargetFramework => "net10.0";
        public string? BuildNumber => "42";
        public string? BuildMachineName => "builder";
        public string? BuildUsername => "user";
        public DateTimeOffset? BuildTimestamp => new DateTimeOffset(2017, 4, 10, 0, 0, 0, TimeSpan.Zero);
        public string? BuildCommitHash => "sha";
        public string? RunbookUri => null;
    }
}
