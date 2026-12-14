using SuperX.Domain.Common;

namespace SuperX.Domain.Catalog;

public sealed class Category : AggregateRoot
{
    private Category() => Name = string.Empty;

    public Category(string name) => Name = Ensure.NotEmpty(name, "Category name", 100);

    public string Name { get; private set; }

    public void Rename(string name) => Name = Ensure.NotEmpty(name, "Category name", 100);
}
