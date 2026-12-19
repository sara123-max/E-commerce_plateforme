using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Domain.Exceptions;
using Microsoft.Extensions.Logging;
using ValidationException = CleanArchitecture.Application.Common.Exceptions.ValidationException;

namespace CleanArchitecture.Application.Common.Behaviours;

public class UnhandledExceptionBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<TRequest> _logger;

    public UnhandledExceptionBehaviour(ILogger<TRequest> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await next();
        }
        catch (Exception ex) when (!IsExpected(ex))
        {
            // Expected answers (invalid input, business rule, wrong password, missing permission, unknown id)
            // are not server errors: they become 4xx ProblemDetails and are not logged here (no stack traces
            // in the console for a wrong password). Security events are recorded in the audit log instead.
            // The request itself is NEVER logged: it may contain passwords, verification codes or tokens.
            var requestName = typeof(TRequest).Name;

            _logger.LogError(ex, "Request: Unhandled Exception for Request {Name}", requestName);

            throw;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is ValidationException
            or DomainException
            or AuthenticationFailedException
            or AccessDeniedException
            or ForbiddenAccessException
            or NotFoundException
            or ResourceNotFoundException;
}
