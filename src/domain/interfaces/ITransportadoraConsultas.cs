using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

public interface ITransportadoraConsultas
{
    /// <param name="cpf">Somente os 11 dígitos.</param>
    /// <returns>Null quando não há cliente com o CPF. Os pedidos vêm do status mais recente ao mais antigo.</returns>
    Task<ClienteComPedidos?> BuscarPedidosAsync(string cpf, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListarCidadesAsync(string uf, CancellationToken cancellationToken);

    /// <summary>Todas as cidades com filial, de qualquer estado.</summary>
    Task<IReadOnlyList<string>> ListarTodasAsCidadesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Filial>> BuscarFiliaisAsync(string cidade, CancellationToken cancellationToken);
}
