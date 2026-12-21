using CleanArchitecture.Application.Common.Interfaces;
using MediatR.Pipeline;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Common.Behaviours;

public class LoggingBehaviour<TRequest> : IRequestPreProcessor<TRequest>
    where TRequest : notnull
{
    private readonly ILogger _logger;
    private readonly IUser _user;

    public LoggingBehaviour(ILogger<TRequest> logger, IUser user)
    {
        _logger = logger;
        _user = user;
    }

    public Task Process(TRequest request, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;

        // The request itself is NEVER logged: it may contain passwords, verification codes or tokens.
        // Only the account id (an opaque number) is written, never the e-mail or phone number (personal data):
        // the account can be found from its id when needed. ({UserId}, not {@UserId}: a plain text value, no object.)
        _logger.LogInformation("Request: {Name} {UserId}", requestName, _user.Id ?? string.Empty);
        return Task.CompletedTask;
    }
}
