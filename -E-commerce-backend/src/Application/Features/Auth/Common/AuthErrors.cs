using FluentValidation.Results;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Application.Features.Auth.Common;

/// <summary>Builds the 400 errors shown next to a form field (French messages, camelCase field names).</summary>
internal static class AuthErrors
{
    public static ValidationException Field(string field, params string[] messages) =>
        new(messages.Select(message => new ValidationFailure(field, message)));
}
