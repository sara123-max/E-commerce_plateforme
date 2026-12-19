using FluentValidation.Results;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Application.Common.Models;

/// <summary>Builds a 400 error shown next to a form field (French message, camelCase field name).</summary>
public static class FieldErrors
{
    public static ValidationException For(string field, params string[] messages) =>
        new(messages.Select(message => new ValidationFailure(field, message)));
}
