using Rawaq.Domain.Identity;

namespace Rawaq.Domain.UnitTests.Identity;

/// <summary>R13: the password policy and the temporary password generator.</summary>
public sealed class PasswordPolicyTests
{
    [Theory]
    [InlineData("Rawaq#Dev2026")]
    [InlineData("Aa1!aaaa")]
    public void A_strong_password_has_no_failed_rules(string password) => Assert.Empty(PasswordPolicy.FailedRules(password));

    [Theory]
    [InlineData("Aa1!aaa", new[] { "length" })]
    [InlineData("aa1!aaaa", new[] { "upper" })]
    [InlineData("AA1!AAAA", new[] { "lower" })]
    [InlineData("Aaa!aaaa", new[] { "digit" })]
    [InlineData("Aa1aaaaa", new[] { "symbol" })]
    [InlineData("abc", new[] { "length", "upper", "digit", "symbol" })]
    [InlineData("", new[] { "length", "upper", "lower", "digit", "symbol" })]
    public void A_weak_password_lists_exactly_the_rules_it_breaks(string password, string[] expected) =>
        Assert.Equal(expected, PasswordPolicy.FailedRules(password));

    [Fact]
    public void A_temporary_password_is_12_characters_satisfies_the_policy_and_is_not_repeated()
    {
        var passwords = Enumerable.Range(0, 200).Select(_ => PasswordPolicy.GenerateTemporary()).ToList();

        Assert.All(passwords, p =>
        {
            Assert.Equal(12, p.Length);
            Assert.Empty(PasswordPolicy.FailedRules(p));
        });
        Assert.Equal(passwords.Count, passwords.Distinct().Count());
    }

    [Fact]
    public void A_requested_length_below_the_minimum_is_raised_to_it() =>
        Assert.Equal(PasswordPolicy.MinLength, PasswordPolicy.GenerateTemporary(3).Length);
}
