namespace SuperX.Domain.Common;

/// <summary>Small guard helpers that turn invalid input into <see cref="DomainException"/>s.</summary>
internal static class Ensure
{
    public static int Positive(int value, string what) =>
        value > 0
            ? value
            : throw new DomainException("validation.not_positive", $"{what} must be greater than zero.");

    public static int NotNegative(int value, string what) =>
        value >= 0
            ? value
            : throw new DomainException("validation.negative", $"{what} cannot be negative.");

    public static Money Positive(Money value, string what) =>
        value.IsPositive
            ? value
            : throw new DomainException("validation.not_positive", $"{what} must be greater than zero.");

    public static string NotEmpty(string? value, string what, int maxLength = 200)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("validation.required", $"{what} is required.");
        }

        if (trimmed.Length > maxLength)
        {
            throw new DomainException("validation.too_long", $"{what} cannot be longer than {maxLength} characters.");
        }

        return trimmed;
    }
}
