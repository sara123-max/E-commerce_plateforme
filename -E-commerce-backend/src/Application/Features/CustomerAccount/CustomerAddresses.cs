using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Application.Features.CustomerAccount;

public sealed record CustomerAddressDto(
    int Id, string? Label, string FullName, string Phone, string Street, string City, string Governorate,
    string? PostalCode, bool IsDefault)
{
    internal static CustomerAddressDto From(CustomerAddress a) =>
        new(a.Id, a.Label, a.FullName, a.Phone, a.Street, a.City, a.Governorate, a.PostalCode, a.IsDefault);
}

/// <summary>The fields of an address form (create and update).</summary>
public interface IAddressFields
{
    string? Label { get; }
    string FullName { get; }
    string Phone { get; }
    string Street { get; }
    string City { get; }
    string Governorate { get; }
    string? PostalCode { get; }
    bool IsDefault { get; }
}

/// <summary>Same rules for creating and editing an address; errors per field (camelCase).</summary>
public abstract class AddressFieldsValidator<T> : AbstractValidator<T>
    where T : IAddressFields
{
    protected AddressFieldsValidator()
    {
        RuleFor(x => x.Label).MaximumLength(50).WithMessage("Le libellé est trop long (50 caractères au plus).")
            .OverridePropertyName("label");
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Le nom du destinataire est obligatoire.")
            .MaximumLength(Customer.FullNameMaxLength).WithMessage("Le nom est trop long.")
            .OverridePropertyName("fullName");
        RuleFor(x => x.Phone)
            .Must(phone => ContactNormalizer.NormalizePhone(phone) is not null).WithMessage("Numéro de téléphone invalide.")
            .OverridePropertyName("phone");
        RuleFor(x => x.Street)
            .NotEmpty().WithMessage("L'adresse est obligatoire.")
            .MaximumLength(300).WithMessage("L'adresse est trop longue.")
            .OverridePropertyName("street");
        RuleFor(x => x.City)
            .NotEmpty().WithMessage("La ville est obligatoire.")
            .MaximumLength(100).WithMessage("Le nom de la ville est trop long.")
            .OverridePropertyName("city");
        RuleFor(x => x.Governorate)
            .Must(g => TunisianGovernorates.Find(g) is not null).WithMessage("Choisissez un gouvernorat de la liste.")
            .OverridePropertyName("governorate");
        RuleFor(x => x.PostalCode)
            .Matches("^[0-9]{4}$").When(x => !string.IsNullOrWhiteSpace(x.PostalCode))
            .WithMessage("Le code postal doit contenir 4 chiffres.")
            .OverridePropertyName("postalCode");
    }
}

/// <summary>Address rules of the Espace Client.</summary>
internal static class CustomerAddressRules
{
    public const int MaxAddresses = 10;

    public static ResourceNotFoundException NotFound() => new("Adresse introuvable.");

    /// <summary>Copies the form into the address (phone normalised, official governorate spelling).</summary>
    public static void Apply(CustomerAddress address, IAddressFields fields)
    {
        address.Update(
            fields.FullName,
            ContactNormalizer.NormalizePhone(fields.Phone)!,
            fields.Street,
            fields.City,
            TunisianGovernorates.Find(fields.Governorate)!);
        address.Label = string.IsNullOrWhiteSpace(fields.Label) ? null : fields.Label.Trim();
        address.PostalCode = string.IsNullOrWhiteSpace(fields.PostalCode) ? null : fields.PostalCode.Trim();
    }

    /// <summary>
    /// The customer's address, found among the addresses of the CURRENT shop (tenant filter) AND of this customer:
    /// another customer's address id answers 404, exactly like an id that does not exist.
    /// </summary>
    public static async Task<CustomerAddress> FindAsync(
        IApplicationDbContext context, Customer customer, int id, CancellationToken cancellationToken) =>
        await context.CustomerAddresses.FirstOrDefaultAsync(a => a.Id == id && a.CustomerId == customer.Id, cancellationToken)
        ?? throw NotFound();

    /// <summary>
    /// Removes the default mark from the customer's other addresses and SAVES at once: the database allows one
    /// default address per customer, so the old one must be cleared before the new one is marked.
    /// </summary>
    public static async Task ClearDefaultAsync(
        IApplicationDbContext context, Customer customer, int? exceptId, CancellationToken cancellationToken)
    {
        var current = await context.CustomerAddresses
            .Where(a => a.CustomerId == customer.Id && a.IsDefault && a.Id != exceptId)
            .ToListAsync(cancellationToken);

        if (current.Count == 0)
        {
            return;
        }

        current.ForEach(a => a.IsDefault = false);
        await context.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>The signed-in customer's addresses, default first.</summary>
public sealed record GetMyAddressesQuery : IRequest<IReadOnlyList<CustomerAddressDto>>;

public sealed class GetMyAddressesQueryHandler : IRequestHandler<GetMyAddressesQuery, IReadOnlyList<CustomerAddressDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;

    public GetMyAddressesQueryHandler(IApplicationDbContext context, CurrentCustomer currentCustomer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
    }

    public async Task<IReadOnlyList<CustomerAddressDto>> Handle(GetMyAddressesQuery request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        var addresses = await _context.CustomerAddresses.AsNoTracking()
            .Where(a => a.CustomerId == customer.Id)
            .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.Id)
            .ToListAsync(cancellationToken);

        return [.. addresses.Select(CustomerAddressDto.From)];
    }
}

public sealed record CreateMyAddressCommand(
    string? Label, string FullName, string Phone, string Street, string City, string Governorate,
    string? PostalCode, bool IsDefault) : IRequest<CustomerAddressDto>, IAddressFields;

public sealed class CreateMyAddressCommandValidator : AddressFieldsValidator<CreateMyAddressCommand>;

public sealed class CreateMyAddressCommandHandler : IRequestHandler<CreateMyAddressCommand, CustomerAddressDto>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;

    public CreateMyAddressCommandHandler(IApplicationDbContext context, CurrentCustomer currentCustomer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
    }

    public async Task<CustomerAddressDto> Handle(CreateMyAddressCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        var count = await _context.CustomerAddresses.CountAsync(a => a.CustomerId == customer.Id, cancellationToken);
        if (count >= CustomerAddressRules.MaxAddresses)
        {
            throw new DomainException(
                $"Vous avez déjà {CustomerAddressRules.MaxAddresses} adresses. Supprimez-en une pour en ajouter une nouvelle.");
        }

        var address = CustomerAddress.Create(request.FullName, request.Phone, request.Street, request.City, request.Governorate);
        CustomerAddressRules.Apply(address, request);

        // The first address is always the default one.
        var makeDefault = request.IsDefault || count == 0;

        return await _context.ExecuteInTransactionAsync(async () =>
        {
            if (makeDefault)
            {
                await CustomerAddressRules.ClearDefaultAsync(_context, customer, exceptId: null, cancellationToken);
            }

            address.IsDefault = makeDefault;
            customer.Addresses.Add(address); // same customer, same shop (composite key)
            await _context.SaveChangesAsync(cancellationToken);

            return CustomerAddressDto.From(address);
        }, cancellationToken);
    }
}

/// <param name="IsDefault">True makes it the default address. False on the current default is ignored: choose another default instead.</param>
public sealed record UpdateMyAddressCommand(
    int Id, string? Label, string FullName, string Phone, string Street, string City, string Governorate,
    string? PostalCode, bool IsDefault) : IRequest<CustomerAddressDto>, IAddressFields;

public sealed class UpdateMyAddressCommandValidator : AddressFieldsValidator<UpdateMyAddressCommand>;

public sealed class UpdateMyAddressCommandHandler : IRequestHandler<UpdateMyAddressCommand, CustomerAddressDto>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;

    public UpdateMyAddressCommandHandler(IApplicationDbContext context, CurrentCustomer currentCustomer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
    }

    public async Task<CustomerAddressDto> Handle(UpdateMyAddressCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);
        var address = await CustomerAddressRules.FindAsync(_context, customer, request.Id, cancellationToken);

        CustomerAddressRules.Apply(address, request);

        return await _context.ExecuteInTransactionAsync(async () =>
        {
            if (request.IsDefault && !address.IsDefault)
            {
                await CustomerAddressRules.ClearDefaultAsync(_context, customer, exceptId: address.Id, cancellationToken);
                address.IsDefault = true;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return CustomerAddressDto.From(address);
        }, cancellationToken);
    }
}

public sealed record DeleteMyAddressCommand(int Id) : IRequest;

public sealed class DeleteMyAddressCommandHandler : IRequestHandler<DeleteMyAddressCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;

    public DeleteMyAddressCommandHandler(IApplicationDbContext context, CurrentCustomer currentCustomer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
    }

    public async Task Handle(DeleteMyAddressCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);
        var address = await CustomerAddressRules.FindAsync(_context, customer, request.Id, cancellationToken);

        // Orders keep their own copy of the delivery address (Phase 4.4), so deleting it changes no order.
        await _context.ExecuteInTransactionAsync(async () =>
        {
            _context.CustomerAddresses.Remove(address);
            await _context.SaveChangesAsync(cancellationToken);

            if (address.IsDefault)
            {
                // The most recent remaining address becomes the default one.
                var next = await _context.CustomerAddresses
                    .Where(a => a.CustomerId == customer.Id)
                    .OrderByDescending(a => a.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (next is not null)
                {
                    next.IsDefault = true;
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }

            return true;
        }, cancellationToken);
    }
}

/// <summary>
/// The customer changes their name. The email / phone used to log in cannot be changed here: a new contact
/// would first need its own verification code (planned later).
/// </summary>
public sealed record UpdateMyCustomerProfileCommand(string FullName) : IRequest<CustomerProfileDto>;

public sealed class UpdateMyCustomerProfileCommandValidator : AbstractValidator<UpdateMyCustomerProfileCommand>
{
    public UpdateMyCustomerProfileCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Le nom complet est obligatoire.")
            .MaximumLength(Customer.FullNameMaxLength).WithMessage("Le nom est trop long.")
            .OverridePropertyName("fullName");
    }
}

public sealed class UpdateMyCustomerProfileCommandHandler : IRequestHandler<UpdateMyCustomerProfileCommand, CustomerProfileDto>
{
    private readonly IApplicationDbContext _context;
    private readonly CurrentCustomer _currentCustomer;

    public UpdateMyCustomerProfileCommandHandler(IApplicationDbContext context, CurrentCustomer currentCustomer)
    {
        _context = context;
        _currentCustomer = currentCustomer;
    }

    public async Task<CustomerProfileDto> Handle(UpdateMyCustomerProfileCommand request, CancellationToken cancellationToken)
    {
        var customer = await _currentCustomer.GetAsync(cancellationToken);

        customer.UpdateProfile(request.FullName, customer.Email, customer.Phone);
        await _context.SaveChangesAsync(cancellationToken);

        return CustomerProfileDto.From(customer);
    }
}
