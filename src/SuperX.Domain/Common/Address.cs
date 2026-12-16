namespace SuperX.Domain.Common;

/// <summary>A postal address. Records give value equality and immutability for free.</summary>
public sealed record Address
{
    public Address(string street, string city, string postalCode, string country)
    {
        Street = Ensure.NotEmpty(street, "Street");
        City = Ensure.NotEmpty(city, "City", 100);
        PostalCode = Ensure.NotEmpty(postalCode, "Postal code", 20);
        Country = Ensure.NotEmpty(country, "Country", 100);
    }

    // The private init accessors are for EF Core, which maps only properties it can set.
    public string Street { get; private init; }
    public string City { get; private init; }
    public string PostalCode { get; private init; }
    public string Country { get; private init; }

    public override string ToString() => $"{Street}, {PostalCode} {City}, {Country}";
}
