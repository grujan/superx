using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Persistence.Converters;

internal sealed class EmailAddressConverter()
    : ValueConverter<EmailAddress, string>(email => email.Value, value => new EmailAddress(value));
