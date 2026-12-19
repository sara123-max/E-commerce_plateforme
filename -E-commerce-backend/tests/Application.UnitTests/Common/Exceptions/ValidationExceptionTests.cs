using CleanArchitecture.Application.Common.Exceptions;
using FluentValidation.Results;

namespace CleanArchitecture.Application.UnitTests.Common.Exceptions;

public class ValidationExceptionTests
{
    [Test]
    public void Default_constructor_creates_an_empty_error_dictionary()
    {
        new ValidationException().Errors.ShouldBeEmpty();
    }

    [Test]
    public void Failures_are_grouped_by_property_name()
    {
        var failures = new List<ValidationFailure>
        {
            new("Name", "Le nom est obligatoire."),
            new("Name", "Le nom est trop long."),
            new("Email", "L'e-mail est invalide."),
        };

        var exception = new ValidationException(failures);

        exception.Errors.Keys.ShouldBe(new[] { "Name", "Email" }, ignoreOrder: true);
        exception.Errors["Name"].ShouldBe(new[] { "Le nom est obligatoire.", "Le nom est trop long." });
        exception.Errors["Email"].ShouldBe(new[] { "L'e-mail est invalide." });
    }
}
