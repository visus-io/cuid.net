namespace Visus.Cuid.Tests;

using System.Text.Json;
using AwesomeAssertions;
#if NET
using System.Security.Cryptography;
#endif

internal sealed class Cuid2Tests
{
    // CUID v2 Length Constants
    private const int s_defaultCuid2Length = 24;

    private const int s_hashDistributionThreshold = 950;
    private const int s_highConcurrencyIterations = 10000;
    private const int s_mediumConcurrencyIterations = 1000;

    // Test Iteration Constants
    private const int s_standardTestIterations = 100;

    [Test]
    [Property("Category", "Construction")]
    [Arguments(3)]
    [Arguments(0)]
    [Arguments(-1)]
    [Arguments(33)]
    [Arguments(100)]
    [Arguments(-100)]
    public void Constructor_WithInvalidLength_ShouldThrowArgumentOutOfRangeException(int length)
    {
        Action act = () => _ = new Cuid2(length);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    [Property("Category", "Construction")]
    [Arguments(4)]
    [Arguments(8)]
    [Arguments(12)]
    [Arguments(16)]
    [Arguments(20)]
    [Arguments(24)]
    [Arguments(28)]
    [Arguments(32)]
    public void Constructor_WithValidLength_ShouldCreateCuidOfCorrectLength(int length)
    {
        Cuid2 cuid = new(length);
        string result = cuid.ToString();

        result.Should().HaveLength(length);
        char.IsLower(result[0]).Should().BeTrue();
        char.IsLetter(result[0]).Should().BeTrue();
    }

    [Test]
    [Property("Category", "Equality")]
    public void EqualityOperators_ShouldWorkCorrectly()
    {
        Cuid2 cuid1 = new();
        Cuid2 cuid2 = cuid1;
        Cuid2 cuid3 = new();

        // Same CUID should be equal
        ( cuid1 == cuid2 ).Should().BeTrue();
        ( cuid1 != cuid2 ).Should().BeFalse();
        cuid1.Equals(cuid2).Should().BeTrue();

        // Different CUIDs should not be equal
        ( cuid1 == cuid3 ).Should().BeFalse();
        ( cuid1 != cuid3 ).Should().BeTrue();
        cuid1.Equals(cuid3).Should().BeFalse();
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithEmpty_ShouldReturnTrueForEmpty()
    {
        Cuid2 empty1 = default;
        Cuid2 empty2 = default;

        empty1.Equals(empty2).Should().BeTrue();
        ( empty1 == empty2 ).Should().BeTrue();
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithEqualButDistinctArrays_ShouldReturnTrue()
    {
        byte[] fingerprint = [1, 2, 3, 4,];
        byte[] random = [5, 6, 7, 8,];

        Cuid2 cuid1 = new(1, 2, fingerprint, 'a', random, s_defaultCuid2Length);
        Cuid2 cuid2 = new(1, 2, (byte[])fingerprint.Clone(), 'a', (byte[])random.Clone(), s_defaultCuid2Length);

        cuid1.Equals(cuid2).Should().BeTrue();
        ( cuid1 == cuid2 ).Should().BeTrue();
        cuid1.GetHashCode().Should().Be(cuid2.GetHashCode());
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithDifferentRandomBytes_ShouldReturnFalse()
    {
        byte[] fingerprint = [1, 2, 3, 4,];

        Cuid2 cuid1 = new(1, 2, fingerprint, 'a', [5, 6, 7, 8,], s_defaultCuid2Length);
        Cuid2 cuid2 = new(1, 2, fingerprint, 'a', [5, 6, 7, 9,], s_defaultCuid2Length);

        cuid1.Equals(cuid2).Should().BeFalse();
        ( cuid1 != cuid2 ).Should().BeTrue();
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithDifferentFingerprint_ShouldReturnFalse()
    {
        byte[] random = [5, 6, 7, 8,];

        Cuid2 cuid1 = new(1, 2, [1, 2, 3, 4,], 'a', random, s_defaultCuid2Length);
        Cuid2 cuid2 = new(1, 2, [1, 2, 3, 5,], 'a', random, s_defaultCuid2Length);

        cuid1.Equals(cuid2).Should().BeFalse();
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithNull_ShouldReturnFalse()
    {
        Cuid2 cuid = new();

        cuid.Equals(null).Should().BeFalse();
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithObject_ShouldWork()
    {
        Cuid2 cuid1 = new();
        object cuid2 = cuid1;

        cuid1.Equals(cuid2).Should().BeTrue();
    }

    [Test]
    [Property("Category", "Equality")]
    public void Equals_WithWrongType_ShouldReturnFalse()
    {
        Cuid2 cuid = new();
        object other = "string";

        cuid.Equals(other).Should().BeFalse();
    }

    [Test]
    [Property("Category", "HashCode")]
    public void GetHashCode_ConsistencyAndUniqueness()
    {
        Cuid2 cuid1 = new();
        Cuid2 cuid2 = new();

        // Same CUID should have consistent hash
        cuid1.GetHashCode().Should().Be(cuid1.GetHashCode());

        // Default CUID should have consistent hash
        default(Cuid2).GetHashCode().Should().Be(default(Cuid2).GetHashCode());

        // Different CUIDs should have different hashes
        cuid1.GetHashCode().Should().NotBe(cuid2.GetHashCode());
    }

    [Test]
    [Property("Category", "HashCode")]
    public void GetHashCode_ShouldDistributeWell()
    {
        HashSet<int> hashes = [];

        for ( int i = 0; i < s_mediumConcurrencyIterations; i++ )
        {
            hashes.Add(new Cuid2().GetHashCode());
        }

        // Expect good distribution - allow for some collisions
        hashes.Count.Should().BeGreaterThan(s_hashDistributionThreshold);
    }
    
    [Test]
    [Property("Category", "Concurrency")]
    public void NewCuid2_ShouldGenerateUniqueIds_InParallel()
    {
        HashSet<string> cuids = new(s_highConcurrencyIterations, StringComparer.Ordinal);

#if NET10_0_OR_GREATER
        Lock lockObj = new();
#else
        object lockObj = new();
#endif

        Parallel.For(0, s_highConcurrencyIterations, _ =>
        {
            Cuid2 cuid = new();
            string cuidString = cuid.ToString();

            lock ( lockObj )
            {
                cuids.Add(cuidString);
            }
        });

        cuids.Should().HaveCount(s_highConcurrencyIterations);
    }

    [Test]
    [Property("Category", "Format")]
    public void ToString_DefaultStruct_ShouldReturnZeros()
    {
        Cuid2 defaultCuid = default;
        string result = defaultCuid.ToString();

        result.Should().Be(new string('0', s_defaultCuid2Length));
    }

    [Test]
    [Property("Category", "Format")]
    public void ToString_ShouldBeLowercaseAlphanumeric()
    {
        Cuid2 cuid = new();
        string result = cuid.ToString();

        // Should be lowercase alphanumeric only
        result.Should().Be(result.ToLowerInvariant());
        result.Should().Match(s => s.All(char.IsLetterOrDigit));
    }

    [Test]
    [Property("Category", "Format")]
    public void ToString_ShouldStartWithLowercaseLetter()
    {
        for ( int i = 0; i < s_standardTestIterations; i++ )
        {
            Cuid2 cuid = new();
            string result = cuid.ToString();

            char firstChar = result[0];
            char.IsLower(firstChar).Should().BeTrue();
            char.IsLetter(firstChar).Should().BeTrue();
        }
    }

#if NET
    [Test]
    [Property("Category", "Hashing")]
    public void ComputeValueFallbackAndNative_ShouldMatchKnownSha3_512Vector()
    {
        // SHA3-512 of 24 zero bytes (16-byte zero timestamp/counter block + 4-byte zero
        // fingerprint + 4-byte zero random), independently verified with Python's hashlib
        // and `openssl dgst -sha3-512`.
        byte[] expectedHash = Convert.FromHexString(
            "b06923bd6534c6d4d435dcfa7593c4887213af25cdc9c3f8e854831af2755e3b229a1f64ed6acaa471e84850d45beb43e46e3aac284e7401c8da98ec41809aa" +
            "f");

        byte[] fingerprint = new byte[4];
        byte[] random = new byte[4];

        Cuid2 cuid = new(0, 0, fingerprint, 'a', random, 32);
        string expected = "a" + Utils.Encode(expectedHash)[..31];

        cuid.ComputeValueFallback().Should().Be(expected);

        if ( SHA3_512.IsSupported )
        {
            cuid.ComputeValueNative().Should().Be(expected);
        }
    }
#endif
}
