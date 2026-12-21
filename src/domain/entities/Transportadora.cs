namespace Cognivox.Domain.Entities;

public sealed record Filial(
    string Nome, string? Endereco, string? Cidade, string? Uf, TimeSpan? HoraAbertura, TimeSpan? HoraFechamento);

/// <param name="StatusDesde">Quando o status mudou pela última vez.</param>
/// <param name="FilialAtual">Filial em que o pedido está neste momento.</param>
public sealed record Pedido(string Descricao, string? Status, DateTime? StatusDesde, Filial? FilialAtual);

public sealed record ClienteComPedidos(string Nome, IReadOnlyList<Pedido> Pedidos);
