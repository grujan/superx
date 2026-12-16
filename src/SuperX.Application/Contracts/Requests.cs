using System.ComponentModel.DataAnnotations;
using SuperX.Domain.Common;
using SuperX.Domain.Users;

namespace SuperX.Application.Contracts;

// Input models. The validation attributes give fast, field-level feedback (HTTP 400 with the
// failing fields) before the request reaches the domain. The domain still enforces every rule
// itself, so nothing depends on the attributes alone.

public sealed record AddressDto(
    [Required, StringLength(200)] string Street,
    [Required, StringLength(100)] string City,
    [Required, StringLength(20)] string PostalCode,
    [Required, StringLength(100)] string Country)
{
    public Address ToDomain() => new(Street, City, PostalCode, Country);
}

public sealed record CreateCategoryRequest([Required, StringLength(100)] string Name);

public sealed record CreateArticleRequest(
    [Required, StringLength(32, MinimumLength = 3), RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "SKU may contain only letters, digits or '-'.")]
    string Sku,
    [Required, StringLength(200)] string Name,
    [Range(0.01, 1_000_000)] decimal Price,
    [Range(0, 0.99)] decimal VatRate,
    [NotEmpty] Guid CategoryId,
    [Range(0, 10_000)] int ReorderLevel = 5,
    [StringLength(2_000)] string? Description = null);

public sealed record ChangePriceRequest([Range(0.01, 1_000_000)] decimal Price);

/// <summary>Search, filter and page through the catalog.</summary>
public sealed record ArticleQuery(
    string? Search = null,
    Guid? CategoryId = null,
    bool IncludeInactive = false,
    int Page = 1,
    int PageSize = 20);

public sealed record RegisterIndividualRequest(
    [Required, StringLength(200)] string Name,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required] AddressDto Address);

public sealed record RegisterCompanyRequest(
    [Required, StringLength(200)] string Name,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required] AddressDto Address,
    [Required, StringLength(20)] string VatNumber,
    [Range(1, 90)] int PaymentTermDays,
    [Range(0.01, 10_000_000)] decimal CreditLimit);

public sealed record BlockClientRequest([Required, StringLength(500)] string Reason);

public sealed record AddCartItemRequest([NotEmpty] Guid ArticleId, [Range(1, 99)] int Quantity);

/// <summary>Zero removes the item.</summary>
public sealed record ChangeCartQuantityRequest([Range(0, 99)] int Quantity);

public sealed record CancelOrderRequest([Required, StringLength(500)] string Reason);

public sealed record RestockRequest(
    [Range(1, 100_000)] int Quantity,
    [Required, StringLength(64)] string Reference);

public sealed record RegisterPaymentRequest(
    [Range(0.01, 10_000_000)] decimal Amount,
    [Required, StringLength(100)] string Reference);

public sealed record CreditNoteLineRequest([NotEmpty] Guid InvoiceLineId, [Range(1, 100_000)] int Quantity);

public sealed record IssueCreditNoteRequest(
    [Required, MinLength(1)] IReadOnlyList<CreditNoteLineRequest> Lines,
    [Required, StringLength(500)] string Reason,
    bool ReturnToStock);

public sealed record SignInRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);

/// <summary>Self-service sign-up for a private customer, who pays by card.</summary>
public sealed record RegisterCustomerRequest(
    [Required, StringLength(200)] string Name,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required] AddressDto Address);

/// <summary>A staff account, or a customer login for an existing client (a company's buyer).</summary>
public sealed record CreateUserRequest(
    [Required, StringLength(200)] string Name,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [EnumDataType(typeof(UserRole))] UserRole Role,
    Guid? ClientId = null);
