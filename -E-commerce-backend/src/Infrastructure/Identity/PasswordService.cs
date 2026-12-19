using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace CleanArchitecture.Infrastructure.Identity;

/// <summary>Applies the ASP.NET Identity password rules (configured in DependencyInjection) before the account exists.</summary>
public sealed class PasswordService : IPasswordService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public PasswordService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<IReadOnlyList<string>> ValidateAsync(string password)
    {
        var errors = new List<string>();
        var probe = new ApplicationUser();

        foreach (var validator in _userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(_userManager, probe, password);
            if (!result.Succeeded)
            {
                errors.AddRange(result.Errors.Select(e => e.Description));
            }
        }

        return errors;
    }

    public string Hash(string password) => _userManager.PasswordHasher.HashPassword(new ApplicationUser(), password);
}
