using CleanArchitecture.Application.Common.Auditing;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Application.Features.CustomerAccount;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Customers;

// The shop's customers, merchant side (spec 4.8, US-024..026, D33). Reading: customers.read. Rename, block / unblock:
// customers.manage. The email and the phone are the customer's login: they are never changed here.
// "Total dépensé" = the sum of the customer's DELIVERED orders (cash on delivery: only those were paid).

public sealed record CustomerListItemDto(
    int Id,
    string FullName,
    string? Email,
    string? Phone,
    bool IsBlocked,
    int OrderCount,
    decimal TotalSpent,
    DateTimeOffset? LastOrderAt,
    DateTimeOffset RegisteredAt);

public sealed record CustomerDetailsDto(
    int Id,
    string FullName,
    string? Email,
    string? Phone,
    bool IsBlocked,
    string? BlockedReason,
    DateTimeOffset RegisteredAt,
    int OrderCount,
    int DeliveredOrderCount,
    decimal TotalSpent,
    DateTimeOffset? LastOrderAt,
    IReadOnlyList<CustomerAddressDto> Addresses,
    int NoteCount);

public sealed record CustomerFileOrderDto(
    int Number, string Reference, DateTimeOffset PlacedAt, int ItemCount, decimal Total, OrderStatus Status, PaymentStatus PaymentStatus);

public enum CustomerStatusFilter
{
    Active = 1,
    Blocked = 2,
}

public enum CustomerSort
{
    /// <summary>Newest accounts first (default).</summary>
    Recent = 1,
    Name = 2,
    /// <summary>Biggest total spent first.</summary>
    TotalSpent = 3,
    /// <summary>Most recent order first; customers who never ordered last.</summary>
    LastOrder = 4,
}

/// <summary>The shop's customers. <paramref name="Search"/>: name, email or phone.</summary>
public sealed record GetCustomersQuery(
    int? Page = null,
    int? PageSize = null,
    string? Search = null,
    CustomerStatusFilter? Status = null,
    CustomerSort? Sort = null) : IRequest<PagedResult<CustomerListItemDto>>;

public sealed class GetCustomersQueryValidator : AbstractValidator<GetCustomersQuery>
{
    public GetCustomersQueryValidator()
    {
        RuleFor(q => q.Search)
            .MaximumLength(100).WithMessage("La recherche est trop longue (100 caractères maximum).")
            .OverridePropertyName("search");
        RuleFor(q => q.Status).IsInEnum().OverridePropertyName("status");
        RuleFor(q => q.Sort).IsInEnum().OverridePropertyName("sort");
    }
}

public sealed class GetCustomersQueryHandler : IRequestHandler<GetCustomersQuery, PagedResult<CustomerListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCustomersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<CustomerListItemDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        // Tenant filter on Customers AND on the Orders subqueries: only the current shop's data.
        var customers = _context.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            customers = customers.Where(c => c.FullName.ToLower().Contains(term)
                                             || (c.Email != null && c.Email.Contains(term))
                                             || (c.Phone != null && c.Phone.Contains(term)));
        }

        customers = request.Status switch
        {
            CustomerStatusFilter.Active => customers.Where(c => !c.IsBlocked),
            CustomerStatusFilter.Blocked => customers.Where(c => c.IsBlocked),
            _ => customers,
        };

        var rows = customers.Select(c => new CustomerRow
        {
            Id = c.Id,
            FullName = c.FullName,
            Email = c.Email,
            Phone = c.Phone,
            IsBlocked = c.IsBlocked,
            RegisteredAt = c.Created,
            OrderCount = _context.Orders.Count(o => o.CustomerId == c.Id),
            TotalSpent = _context.Orders
                .Where(o => o.CustomerId == c.Id && o.Status == OrderStatus.Delivered)
                .Sum(o => (decimal?)o.Total) ?? 0m,
            LastOrderAt = _context.Orders.Where(o => o.CustomerId == c.Id).Max(o => (DateTimeOffset?)o.PlacedAt),
        });

        rows = request.Sort switch
        {
            CustomerSort.Name => rows.OrderBy(r => r.FullName).ThenBy(r => r.Id),
            CustomerSort.TotalSpent => rows.OrderByDescending(r => r.TotalSpent).ThenByDescending(r => r.Id),
            // PostgreSQL puts NULL first in a descending sort: customers without orders are sent to the end explicitly.
            CustomerSort.LastOrder => rows.OrderByDescending(r => r.LastOrderAt != null)
                .ThenByDescending(r => r.LastOrderAt).ThenByDescending(r => r.Id),
            _ => rows.OrderByDescending(r => r.RegisteredAt).ThenByDescending(r => r.Id),
        };

        var page = await rows.ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<CustomerListItemDto>(
            [
                .. page.Items.Select(r => new CustomerListItemDto(
                    r.Id, r.FullName, r.Email, r.Phone, r.IsBlocked, r.OrderCount, r.TotalSpent, r.LastOrderAt, r.RegisteredAt)),
            ],
            page.Page, page.PageSize, page.Total);
    }

    private sealed class CustomerRow
    {
        public int Id { get; init; }
        public string FullName { get; init; } = string.Empty;
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public bool IsBlocked { get; init; }
        public DateTimeOffset RegisteredAt { get; init; }
        public int OrderCount { get; init; }
        public decimal TotalSpent { get; init; }
        public DateTimeOffset? LastOrderAt { get; init; }
    }
}

/// <summary>Reads one customer's file in the current shop (tenant-filtered: another shop's customer is "not found").</summary>
public sealed class MerchantCustomerReader
{
    private readonly IApplicationDbContext _context;

    public MerchantCustomerReader(IApplicationDbContext context)
    {
        _context = context;
    }

    public static ResourceNotFoundException NotFound() => new("Client introuvable.");

    public async Task<CustomerDetailsDto> ReadAsync(int id, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers.AsNoTracking()
                           .Include(c => c.Addresses)
                           .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                       ?? throw NotFound();

        var orders = _context.Orders.Where(o => o.CustomerId == id);
        var orderCount = await orders.CountAsync(cancellationToken);
        var delivered = orders.Where(o => o.Status == OrderStatus.Delivered);
        var deliveredCount = await delivered.CountAsync(cancellationToken);
        var totalSpent = await delivered.SumAsync(o => (decimal?)o.Total, cancellationToken) ?? 0m;
        var lastOrderAt = await orders.MaxAsync(o => (DateTimeOffset?)o.PlacedAt, cancellationToken);

        var noteCount = await _context.CustomerNotes.CountAsync(n => n.CustomerId == id, cancellationToken);

        return new CustomerDetailsDto(
            customer.Id, customer.FullName, customer.Email, customer.Phone, customer.IsBlocked, customer.BlockedReason,
            customer.Created,
            orderCount, deliveredCount, totalSpent, lastOrderAt,
            [.. customer.Addresses.OrderByDescending(a => a.IsDefault).ThenBy(a => a.Id).Select(CustomerAddressDto.From)],
            noteCount);
    }
}

public sealed record GetCustomerQuery(int Id) : IRequest<CustomerDetailsDto>;

public sealed class GetCustomerQueryHandler : IRequestHandler<GetCustomerQuery, CustomerDetailsDto>
{
    private readonly MerchantCustomerReader _reader;

    public GetCustomerQueryHandler(MerchantCustomerReader reader)
    {
        _reader = reader;
    }

    public Task<CustomerDetailsDto> Handle(GetCustomerQuery request, CancellationToken cancellationToken) =>
        _reader.ReadAsync(request.Id, cancellationToken);
}

/// <summary>A customer's orders, newest first (the customer file's history).</summary>
public sealed record GetCustomerOrdersQuery(int Id, int? Page = null, int? PageSize = null)
    : IRequest<PagedResult<CustomerFileOrderDto>>;

public sealed class GetCustomerOrdersQueryHandler : IRequestHandler<GetCustomerOrdersQuery, PagedResult<CustomerFileOrderDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCustomerOrdersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<CustomerFileOrderDto>> Handle(GetCustomerOrdersQuery request, CancellationToken cancellationToken)
    {
        if (!await _context.Customers.AnyAsync(c => c.Id == request.Id, cancellationToken))
        {
            throw MerchantCustomerReader.NotFound();
        }

        var page = await _context.Orders.AsNoTracking()
            .Where(o => o.CustomerId == request.Id)
            .OrderByDescending(o => o.PlacedAt).ThenByDescending(o => o.Number)
            .Select(o => new
            {
                o.Number,
                o.PlacedAt,
                ItemCount = o.Items.Sum(i => i.Quantity),
                o.Total,
                o.Status,
                PaymentStatus = o.Payment != null ? o.Payment.Status : PaymentStatus.Pending,
            })
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);

        return new PagedResult<CustomerFileOrderDto>(
            [
                .. page.Items.Select(o => new CustomerFileOrderDto(
                    o.Number, $"#{o.Number}", o.PlacedAt, o.ItemCount, o.Total, o.Status, o.PaymentStatus)),
            ],
            page.Page, page.PageSize, page.Total);
    }
}

/// <summary>The shop corrects the customer's name (D33). Email and phone are the login and stay unchanged.</summary>
public sealed record RenameCustomerCommand(int Id, string FullName) : IRequest<CustomerDetailsDto>;

public sealed class RenameCustomerCommandValidator : AbstractValidator<RenameCustomerCommand>
{
    public RenameCustomerCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Le nom complet est obligatoire.")
            .MaximumLength(Customer.FullNameMaxLength).WithMessage("Le nom est trop long.")
            .OverridePropertyName("fullName");
    }
}

/// <summary>Blocks a customer (D33): login, refresh and every request of their open sessions are refused.</summary>
public sealed record BlockCustomerCommand(int Id, string Reason) : IRequest<CustomerDetailsDto>;

public sealed class BlockCustomerCommandValidator : AbstractValidator<BlockCustomerCommand>
{
    public BlockCustomerCommandValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Indiquez la raison du blocage.")
            .MaximumLength(Customer.BlockedReasonMaxLength)
            .WithMessage($"La raison est trop longue ({Customer.BlockedReasonMaxLength} caractères maximum).")
            .OverridePropertyName("reason");
    }
}

public sealed record UnblockCustomerCommand(int Id) : IRequest<CustomerDetailsDto>;

public sealed class CustomerManagementHandlers :
    IRequestHandler<RenameCustomerCommand, CustomerDetailsDto>,
    IRequestHandler<BlockCustomerCommand, CustomerDetailsDto>,
    IRequestHandler<UnblockCustomerCommand, CustomerDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly MerchantCustomerReader _reader;
    private readonly AuditTrail _audit;
    private readonly ITenantContext _tenant;
    private readonly IUser _user;

    public CustomerManagementHandlers(
        IApplicationDbContext context, MerchantCustomerReader reader, AuditTrail audit, ITenantContext tenant, IUser user)
    {
        _context = context;
        _reader = reader;
        _audit = audit;
        _tenant = tenant;
        _user = user;
    }

    public Task<CustomerDetailsDto> Handle(RenameCustomerCommand request, CancellationToken cancellationToken) =>
        ChangeAsync(request.Id, AuditActions.CustomerRenamed, customer =>
        {
            var before = customer.FullName;
            customer.Rename(request.FullName);
            return new { from = before, to = customer.FullName };
        }, cancellationToken);

    public Task<CustomerDetailsDto> Handle(BlockCustomerCommand request, CancellationToken cancellationToken) =>
        ChangeAsync(request.Id, AuditActions.CustomerBlocked, customer =>
        {
            customer.Block(request.Reason);
            return new { reason = customer.BlockedReason };
        }, cancellationToken);

    public Task<CustomerDetailsDto> Handle(UnblockCustomerCommand request, CancellationToken cancellationToken) =>
        ChangeAsync(request.Id, AuditActions.CustomerUnblocked, customer =>
        {
            var reason = customer.BlockedReason;
            customer.Unblock();
            return new { previousReason = reason };
        }, cancellationToken);

    private async Task<CustomerDetailsDto> ChangeAsync(
        int id, string action, Func<Customer, object> change, CancellationToken cancellationToken)
    {
        var userId = _user.Id ?? throw new UnauthorizedAccessException();

        // Tenant-filtered: another shop's customer is not found.
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                       ?? throw MerchantCustomerReader.NotFound();

        var details = change(customer);

        // Written in the same SaveChanges as the change itself.
        _audit.Add(new AuditEntry(
            action, userId, UserName: null, IpAddress: null, _tenant.StoreId,
            EntityType: nameof(Customer), EntityId: customer.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            NewValues: AuditTrail.Details(details)));

        await _context.SaveChangesAsync(cancellationToken);

        return await _reader.ReadAsync(id, cancellationToken);
    }
}
