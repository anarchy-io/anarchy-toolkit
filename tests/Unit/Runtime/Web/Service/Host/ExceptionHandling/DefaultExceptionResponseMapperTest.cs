using Anarchy.Toolkit.Core.Health.Reports;
using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage.Exceptions;
using Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Service.Host.ExceptionHandling;

public class DefaultExceptionResponseMapperTest
{
    [Theory]
    [InlineData(typeof(InvalidOperationException), StatusCodes.Status400BadRequest)]
    [InlineData(typeof(Newtonsoft.Json.JsonException), StatusCodes.Status400BadRequest)]
    [InlineData(typeof(ApplicationException), StatusCodes.Status500InternalServerError)]
    public void Map_KeepsTheLegacyStatusCodes(Type exceptionType, int expected)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType, "boom")!;

        var response = Mapper(environmentName: "Development").Map(new DefaultHttpContext(), exception);

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public void Map_UsesTheBaseExceptionOfAUnitOfWorkSessionException()
    {
        var exception = new UnitOfWorkSessionException("session", new InvalidOperationException("inner"));

        Mapper(environmentName: "Development").Map(new DefaultHttpContext(), exception)
            .StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public void Map_Locally_WritesTheFullExceptionReport()
    {
        var response = Mapper(environmentName: "Development")
            .Map(new DefaultHttpContext(), new ApplicationException("outer", new Exception("inner")));

        var report = response.Body.Should().BeOfType<ExceptionReport>().Subject;
        report.OriginalException.Should().Be("inner");
        report.Stack.Should().HaveCount(2);
    }

    [Fact]
    public void Map_Remotely_RedactsTheDetails()
    {
        var response = Mapper(environmentName: "QA")
            .Map(new DefaultHttpContext(), new ApplicationException("secret", new Exception("inner secret")));

        var report = response.Body.Should().BeOfType<RedactedExceptionReport>().Subject;
        report.FinalException.Should().Be(new ExceptionHandlingOptions().GenericMessage);
        report.ExceptionType.Should().Be(typeof(ApplicationException).FullName);
    }

    [Fact]
    public void Map_WithIncludeExceptionDetails_OverridesTheEnvironment()
    {
        Mapper(environmentName: "QA", new ExceptionHandlingOptions { IncludeExceptionDetails = true })
            .Map(new DefaultHttpContext(), new ApplicationException("visible"))
            .Body.Should().BeOfType<ExceptionReport>();

        Mapper(environmentName: "Development", new ExceptionHandlingOptions { IncludeExceptionDetails = false })
            .Map(new DefaultHttpContext(), new ApplicationException("hidden"))
            .Body.Should().BeOfType<RedactedExceptionReport>();
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("QA", false)]
    public void Map_WithProblemDetails_WritesAProblemFollowingTheRedactionRule(string environmentName, bool detailed)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/orders";

        var response = Mapper(environmentName, new ExceptionHandlingOptions { UseProblemDetails = true })
            .Map(context, new InvalidOperationException("bad input", new Exception("root")));

        response.ContentType.Should().Be(DefaultExceptionResponseMapper.ProblemJsonContentType);
        var problem = response.Body.Should().BeOfType<ProblemDetails>().Subject;
        problem.Status.Should().Be(StatusCodes.Status400BadRequest);
        problem.Title.Should().Be("Bad Request");
        problem.Instance.Should().Be("/orders");
        problem.Extensions["exceptionType"].Should().Be(typeof(InvalidOperationException).FullName);
        if (detailed)
        {
            problem.Detail.Should().Be("bad input");
            problem.Extensions.Should().ContainKeys("originalException", "stack");
        }
        else
        {
            problem.Detail.Should().Be(new ExceptionHandlingOptions().GenericMessage);
            problem.Extensions.Should().NotContainKeys("originalException", "stack");
        }
    }

    private static DefaultExceptionResponseMapper Mapper(string environmentName, ExceptionHandlingOptions? options = null) =>
        new(options ?? new ExceptionHandlingOptions(), new TestEnvironment(environmentName));

    private sealed class TestEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
