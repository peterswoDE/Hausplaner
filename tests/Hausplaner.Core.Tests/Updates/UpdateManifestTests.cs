using System.Security.Cryptography;
using System.Text;
using Hausplaner.Core.Updates;

namespace Hausplaner.Core.Tests.Updates;

public class UpdateManifestTests
{
    private static readonly string Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("setup")));

    [Fact]
    public void Parse_ReadsAValidManifest()
    {
        var m = UpdateManifest.Parse($$"""{ "version": "v0.3", "url": "https://example.org/Hausplaner-Setup-0.3.0.exe", "sha256": "{{Hash}}", "notes": "Neu: Leitungen" }""");
        Assert.NotNull(m);
        Assert.Equal(new Version(0, 3, 0, 0), m.Version);
        Assert.Equal("Neu: Leitungen", m.Notes);
        Assert.True(m.IsNewerThan(new Version(0, 2, 9)));
        Assert.False(m.IsNewerThan(new Version(0, 3)));
        Assert.False(m.IsNewerThan(new Version(0, 3, 0)));
        Assert.True(m.Matches(Encoding.UTF8.GetBytes("setup")));
        Assert.False(m.Matches(Encoding.UTF8.GetBytes("evil")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{ \"version\": \"x\", \"url\": \"https://a.b/c.exe\", \"sha256\": \"HASH\" }")]
    [InlineData("{ \"version\": \"1.0\", \"url\": \"http://a.b/c.exe\", \"sha256\": \"HASH\" }")] // no https
    [InlineData("{ \"version\": \"1.0\", \"url\": \"https://a.b/c.exe\", \"sha256\": \"abc\" }")]
    [InlineData("{ \"version\": 1, \"url\": \"https://a.b/c.exe\", \"sha256\": \"HASH\" }")]
    public void Parse_RejectsMalformedManifests(string json) =>
        Assert.Null(UpdateManifest.Parse(json.Replace("HASH", Hash)));
}
