using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Persistence.Converters;

internal sealed class VatRateConverter()
    : ValueConverter<VatRate, decimal>(rate => rate.Value, value => new VatRate(value));
