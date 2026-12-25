using Rawaq.Domain.Identity;

namespace Rawaq.Domain.UnitTests.Identity;

/// <summary>R23: the codes match RFC 6238, work once, and the recovery codes survive sloppy typing.</summary>
public sealed class TotpTests
{
    private static readonly byte[] RfcSecret = "12345678901234567890"u8.ToArray();

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1111111111, "050471")]
    [InlineData(1234567890, "005924")]
    [InlineData(2000000000, "279037")]
    [InlineData(20000000000, "353130")]
    public void The_codes_are_those_of_rfc_6238(long unixSeconds, string expected) =>
        Assert.Equal(expected, Totp.CodeAt(RfcSecret, Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(unixSeconds))));

    [Fact]
    public void The_secret_is_shown_as_base32() => Assert.Equal("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", Totp.ToBase32(RfcSecret));

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void One_step_of_clock_drift_is_accepted(int steps, bool accepted)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1234567890);
        var step = Totp.StepAt(now) + steps;

        Assert.Equal(accepted ? step : null, Totp.Match(RfcSecret, Totp.CodeAt(RfcSecret, step), now, 0));
    }

    [Fact]
    public void A_used_code_is_refused_and_so_is_anything_that_is_not_a_code()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1234567890);
        var step = Totp.StepAt(now);

        Assert.Null(Totp.Match(RfcSecret, "005924", now, step));
        Assert.Null(Totp.Match(RfcSecret, "000000", now, 0));
        Assert.Null(Totp.Match(RfcSecret, "", now, 0));
        Assert.Null(Totp.Match(RfcSecret, "0059245", now, 0));
    }

    [Fact]
    public void Recovery_codes_are_ten_different_ones_and_typing_them_loosely_still_works()
    {
        var codes = RecoveryCodes.Generate();

        Assert.Equal(RecoveryCodes.Count, codes.Distinct().Count());
        Assert.All(codes, c => Assert.Matches("^[A-HJ-NP-Z2-9]{5}-[A-HJ-NP-Z2-9]{5}$", c));
        Assert.Equal(RecoveryCodes.Hash(codes[0]), RecoveryCodes.Hash(" " + codes[0].ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal)));
        Assert.Equal("123456", RecoveryCodes.Normalize("١٢٣ ٤٥٦"));
    }
}
