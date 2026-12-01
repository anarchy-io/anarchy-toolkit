using Anarchy.Toolkit.Runtime.Web.MockServer.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.MockServer.Service;

public class ExpectationLoaderTest
{
    [Fact]
    public void SplitGlob_GivenGlobAtFilesystemRoot_PreservesRoot()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;
        var glob = Path.Combine(root, "*.json");

        var (directory, pattern) = ExpectationLoader.SplitGlob(glob);

        directory.Should().Be(root);
        pattern.Should().Be("*.json");
    }

    [Fact]
    public void Resolve_GivenAbsoluteGlob_FindsNestedExpectation()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var nested = Path.Combine(directory, "nested");
        Directory.CreateDirectory(nested);
        var file = Path.Combine(nested, "expectation.json");
        try
        {
            File.WriteAllText(file, "{}");
            var (files, missing) = ExpectationLoader.Resolve([Path.Combine(directory, "**", "*.json")]);

            files.Should().Equal(file);
            missing.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Load_WarnsByDefaultAndRejectsUnsupportedMembersInStrictMode()
    {
        var directory = Directory.CreateTempSubdirectory("mock-validation-").FullName;
        var file = Path.Combine(directory, "expectations.json");
        try
        {
            File.WriteAllText(file, """
                [{ "id": "fallback", "httpRequest": { "pathParameters": { "id": ["1"] }, "cookies": {} },
                   "httpResponse": { "statusCode": 404 }, "httpForward": { "host": "example.test" } },
                 { "httpRequest": { "body": { "type": "JSON_PATH", "jsonPath": "$.id" } } }]
                """);
            var normal = ExpectationLoader.Load([directory]);
            var strict = ExpectationLoader.Load([directory], strict: true);

            normal.Expectations.Should().HaveCount(2);
            normal.Errors.Should().BeEmpty();
            normal.Warnings.Select(w => w.Warning).Should().Contain(w => w.Contains("pathParameters"));
            normal.Warnings.Select(w => w.Warning).Should().Contain(w => w.Contains("cookies"));
            normal.Warnings.Select(w => w.Warning).Should().Contain(w => w.Contains("httpForward"));
            normal.Warnings.Select(w => w.Warning).Should().Contain(w => w.Contains("JSON_PATH"));
            strict.Expectations.Should().BeEmpty();
            strict.Errors.Should().ContainSingle();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Parse_SupportedFormsAndArbitraryJsonPayloads_HaveNoWarnings()
    {
        const string json = """
            [{ "httpRequest": { "method": "POST", "path": "/items/[0-9]+",
                 "headers": { "Content-Type": ["application/json"] },
                 "body": { "type": "JSON", "json": { "type": "custom", "not": 1 }, "matchType": "STRICT" } },
               "httpResponse": { "body": { "type": "invoice", "not": true }, "delay": { "value": 1, "timeUnit": "SECONDS" } } },
             { "id": "catch-all", "priority": -1000, "httpRequest": {}, "httpResponse": { "statusCode": 404 } }]
            """;
        var expectations = ExpectationLoader.Parse(json, "test", strict: true, out var warnings);

        expectations.Should().HaveCount(2);
        warnings.Should().BeEmpty();
        expectations[1].HttpRequest.Path.Should().BeNull();
    }
}
