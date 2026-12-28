using Anarchy.Toolkit.Testing.Aws.Fixture;
using AwesomeAssertions;
using global::System.Security.Cryptography;
using global::System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Aws.Fixture;

public class SqsMessageFixtureTest
{
    public static TheoryData<object, string> Payloads => new()
    {
        { new { OrderId = 42, Name = "Ação <&>" }, "{\"OrderId\":42,\"Name\":\"Ação <&>\"}" },
        { "olá", "\"olá\"" }
    };

    [Theory]
    [MemberData(nameof(Payloads))]
    public void WithUncompressedBody_HashesTheEmittedUtf8Body(object payload, string expectedBody)
    {
        var message = SqsMessageFixture.WithUncompressedBody(payload);

        message.Body.Should().Be(expectedBody);
        message.Md5OfBody.Should().Be(Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(expectedBody))));
    }

    [Fact]
    public void WithUncompressedBody_WithoutPayload_HasNoBodyNorChecksum()
    {
        var message = SqsMessageFixture.WithUncompressedBody();

        message.Body.Should().BeNull();
        message.Md5OfBody.Should().BeNull();
    }
}
