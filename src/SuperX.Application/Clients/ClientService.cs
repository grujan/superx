using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;

namespace SuperX.Application.Clients;

public sealed class ClientService(IRepository<Client> clients, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<ClientDto>> ListAsync(CancellationToken ct = default) =>
        [.. (await clients.ListAsync(ct: ct)).OrderBy(c => c.Name).Select(ClientDto.From)];

    public async Task<ClientDto> GetAsync(Guid clientId, CancellationToken ct = default) =>
        ClientDto.From(await clients.GetRequiredAsync(clientId, ct));

    public Task<Guid> RegisterIndividualAsync(RegisterIndividualRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var client = Client.Individual(request.Name, new EmailAddress(request.Email), request.Address.ToDomain());
        return RegisterAsync(client, ct);
    }

    public Task<Guid> RegisterCompanyAsync(RegisterCompanyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var client = Client.Company(
            request.Name,
            new EmailAddress(request.Email),
            request.Address.ToDomain(),
            request.VatNumber,
            request.PaymentTermDays,
            Money.Eur(request.CreditLimit));
        return RegisterAsync(client, ct);
    }

    public async Task BlockAsync(Guid clientId, string reason, CancellationToken ct = default)
    {
        var client = await clients.GetRequiredAsync(clientId, ct);
        client.Block(reason);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task UnblockAsync(Guid clientId, CancellationToken ct = default)
    {
        var client = await clients.GetRequiredAsync(clientId, ct);
        client.Unblock();
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Guid> RegisterAsync(Client client, CancellationToken ct)
    {
        var email = client.Email;
        if (await clients.FirstOrDefaultAsync(c => c.Email == email, ct) is not null)
        {
            throw new ConflictException($"A client with email {email} is already registered.");
        }

        await clients.AddAsync(client, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return client.Id;
    }
}
