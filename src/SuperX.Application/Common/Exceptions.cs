namespace SuperX.Application.Common;

/// <summary>The requested record does not exist. The API maps this to 404.</summary>
public sealed class NotFoundException(string entity, object key)
    : Exception($"{entity} '{key}' was not found.")
{
    public string Entity { get; } = entity;
    public object Key { get; } = key;
}

/// <summary>
/// The request clashes with existing data, for example a duplicate SKU, or with a change someone
/// else saved first. The API maps this to 409 with <see cref="Code"/>.
/// </summary>
public sealed class ConflictException(string message, string code = "conflict", Exception? innerException = null)
    : Exception(message, innerException)
{
    public string Code { get; } = code;
}
