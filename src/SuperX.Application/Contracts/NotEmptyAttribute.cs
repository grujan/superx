using System.ComponentModel.DataAnnotations;

namespace SuperX.Application.Contracts;

/// <summary>Rejects <see cref="Guid.Empty"/>, which <c>[Required]</c> lets through for a non-nullable Guid.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class NotEmptyAttribute() : ValidationAttribute("The {0} field is required.")
{
    public override bool IsValid(object? value) => value is not Guid id || id != Guid.Empty;
}
