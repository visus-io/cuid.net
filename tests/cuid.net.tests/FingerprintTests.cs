namespace Visus.Cuid.Tests;

using System.Text;
#if !NET
using System.Runtime.InteropServices;
#endif
using Abstractions;
using AwesomeAssertions;

internal sealed class FingerprintTests
{
    private const string s_hexPattern = "^[0-9A-F]+$";

#if NET
    private static readonly int s_expectedGeneratedLength = OperatingSystem.IsWindows() ? 15 : 64;
#else
    private static readonly int s_expectedGeneratedLength =
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? 15 : 64;
#endif

    [Test]
    [Property("Category", "Fingerprint")]
    public void GenerateSystemName_ShouldReturnHexStringOfPlatformLength()
    {
        string result = Fingerprint.GenerateSystemName();

        result.Should().HaveLength(s_expectedGeneratedLength);
        result.Should().MatchRegex(s_hexPattern);
    }

    [Test]
    [Property("Category", "Fingerprint")]
    public void GetSystemName_WithMachineName_ShouldReturnMachineName()
    {
        string result = Fingerprint.GetSystemName(static () => "HOST");

        result.Should().Be("HOST");
    }

    [Test]
    [Property("Category", "Fingerprint")]
    [Arguments("")]
    [Arguments(" ")]
    [Arguments(null)]
    public void GetSystemName_WithMissingMachineName_ShouldGenerateName(string machineName)
    {
        string result = Fingerprint.GetSystemName(() => machineName!);

        result.Should().HaveLength(s_expectedGeneratedLength);
        result.Should().MatchRegex(s_hexPattern);
    }

    [Test]
    [Property("Category", "Fingerprint")]
    public void GetSystemName_WhenProviderThrows_ShouldGenerateName()
    {
        string result = Fingerprint.GetSystemName(static () => throw new InvalidOperationException());

        result.Should().HaveLength(s_expectedGeneratedLength);
        result.Should().MatchRegex(s_hexPattern);
    }

    [Test]
    [Property("Category", "Fingerprint")]
    public void GetSystemName_WithNullProvider_ShouldThrowArgumentNullException()
    {
        Action act = () => Fingerprint.GetSystemName(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Test]
    [Property("Category", "Fingerprint")]
    public void Generate_VersionOne_ShouldReturnFourBytes()
    {
        byte[] result = Fingerprint.Generate(FingerprintVersion.One);

        result.Should().HaveCount(4);
    }

    [Test]
    [Property("Category", "Fingerprint")]
    public void Generate_VersionTwo_ShouldStartWithMachineName()
    {
        byte[] machineName = Encoding.UTF8.GetBytes(Environment.MachineName);

        byte[] result = Fingerprint.Generate();

        result.Should().HaveCountGreaterThan(machineName.Length + sizeof(int));
        result.Take(machineName.Length).Should().Equal(machineName);
    }
}
