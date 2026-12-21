using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CleanArchitecture.Web.Infrastructure;

/// <summary>
/// Converts well-known application exceptions into RFC 9110-compliant <see cref="ProblemDetails"/> responses,
/// mapping <see cref="ValidationException"/> → 400, <see cref="NotFoundException"/> and
/// <see cref="ResourceNotFoundException"/> (French message) → 404,
/// <see cref="UnauthorizedAccessException"/> → 401, <see cref="ForbiddenAccessException"/> → 403,
/// <see cref="DomainException"/> (a business rule refused the action) → 400 with the French message,
/// <see cref="ConflictException"/> (the data changed meanwhile) → 409 with the French message,
/// and <see cref="MessageDeliveryUnavailableException"/> (no email/SMS provider) → 503.
/// A malformed request (<see cref="BadHttpRequestException"/>) keeps its own status (400, 413...).
/// Any other exception is a bug or an outage: 500 with a generic French message, never the exception's text (it may
/// hold data or internals). The exception itself is logged here (and so kept in the system logs, D48). Without this
/// last case an unknown exception produced no proper response at all.
/// </summary>
public class ProblemDetailsExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ProblemDetailsExceptionHandler> _logger;

    public ProblemDetailsExceptionHandler(ILogger<ProblemDetailsExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, problemDetails) = exception switch
        {
            ValidationException ve => (StatusCodes.Status400BadRequest, (ProblemDetails)new ValidationProblemDetails(ve.Errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
            }),
            ResourceNotFoundException rne => (StatusCodes.Status404NotFound, new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                Title = "Introuvable.",
                Detail = rne.Message
            }),
            NotFoundException ne => (StatusCodes.Status404NotFound, new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                Title = "The specified resource was not found.",
                Detail = ne.Message
            }),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2"
            }),
            ForbiddenAccessException => (StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
            }),
            ConflictException ce => (StatusCodes.Status409Conflict, new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflit.",
                Detail = ce.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
            }),
            DomainException de => (StatusCodes.Status400BadRequest, new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Action impossible.",
                Detail = de.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
            }),
            AuthenticationFailedException ae => (StatusCodes.Status401Unauthorized, new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Authentification requise.",
                Detail = ae.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2"
            }),
            AccessDeniedException ade => (StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Accès refusé.",
                Detail = ade.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
            }),
            MessageDeliveryUnavailableException => (StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Envoi impossible.",
                Detail = "Le service d'envoi d'e-mails ou de SMS n'est pas disponible. Réessayez plus tard.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.6.4"
            }),
            BadHttpRequestException bre => (bre.StatusCode, new ProblemDetails
            {
                Status = bre.StatusCode,
                Title = "Requête invalide.",
                Detail = "La requête envoyée est mal formée.",
            }),
            _ => (StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Erreur inattendue.",
                Detail = "Une erreur inattendue est survenue. Réessayez plus tard ; si le problème continue, contactez le support.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1"
            })
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            // Once an exception is handled here, ASP.NET Core no longer logs it: it is logged here (method and path
            // only, never the body or the query string), so it also reaches the system logs (D48).
            _logger.LogError(exception, "Unexpected error on {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path.Value);
        }

        httpContext.Response.StatusCode = statusCode;
        // Serialize with the REAL type: written as plain ProblemDetails, a ValidationProblemDetails would
        // silently lose its "errors" (the per-field messages the frontend displays).
        await httpContext.Response.WriteAsJsonAsync(problemDetails, problemDetails.GetType(), cancellationToken);
        return true;
    }
}
