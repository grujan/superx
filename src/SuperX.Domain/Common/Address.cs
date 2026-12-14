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

    public string Street { get; }
    public string City { get; }
    public string PostalCode { get; }
    public string Country { get; }

    public override string ToString() => $"{Street}, {PostalCode} {City}, {Country}";
}
