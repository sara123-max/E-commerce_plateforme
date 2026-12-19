using CleanArchitecture.Domain.Common;

namespace CleanArchitecture.Domain.UnitTests.Common;

public class ContactNormalizerTests
{
    [TestCase("98123456", "+21698123456")]
    [TestCase("98 123 456", "+21698123456")]
    [TestCase("+216 98 123 456", "+21698123456")]
    [TestCase("0021698123456", "+21698123456")]
    [TestCase("21698123456", "+21698123456")]
    [TestCase("+33 6 12 34 56 78", "+33612345678")]
    public void Valid_numbers_are_normalised_to_E164(string input, string expected)
    {
        ContactNormalizer.NormalizePhone(input).ShouldBe(expected);
    }

    [TestCase("123")]
    [TestCase("12345678")]          // Tunisian numbers never start with 1
    [TestCase("+216 98 123")]
    [TestCase("abcdefgh")]
    [TestCase("")]
    [TestCase(null)]
    public void Invalid_numbers_are_rejected(string? input)
    {
        ContactNormalizer.NormalizePhone(input).ShouldBeNull();
    }

    [Test]
    public void Emails_are_trimmed_and_lower_cased()
    {
        ContactNormalizer.NormalizeEmail("  Amina@Mail.TN ").ShouldBe("amina@mail.tn");
        ContactNormalizer.NormalizeEmail("  ").ShouldBeNull();
    }
}
