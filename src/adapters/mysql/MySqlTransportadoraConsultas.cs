using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using MySqlConnector;

namespace Cognivox.Adapters.MySql;

/// <summary>Consultas, só de leitura, ao banco da transportadora.</summary>
public sealed class MySqlTransportadoraConsultas : ITransportadoraConsultas, IAsyncDisposable
{
    private const string SelecionarPedidos = """
        SELECT c.nome AS cliente, p.descricao, s.descricao AS status, p.data_modificacao,
               f.nome, f.Endereco, f.Cidade, f.UF, f.HoraAbertura, f.HoraFechamento
        FROM cliente c
        LEFT JOIN pedido p ON p.cliente_id = c.id
        LEFT JOIN status_pedido s ON s.id = p.status_id
        LEFT JOIN filial f ON f.id = p.filial_id
        WHERE c.cpf = @valor
        ORDER BY p.data_modificacao DESC
        """;

    private const string SelecionarCidades =
        "SELECT DISTINCT Cidade FROM filial WHERE UF = @valor AND Cidade IS NOT NULL ORDER BY Cidade";

    private const string SelecionarTodasAsCidades =
        "SELECT DISTINCT Cidade FROM filial WHERE Cidade IS NOT NULL ORDER BY Cidade";

    private const string SelecionarFiliais = """
        SELECT nome, Endereco, Cidade, UF, HoraAbertura, HoraFechamento
        FROM filial WHERE Cidade = @valor ORDER BY nome
        """;

    private readonly MySqlDataSource _dataSource;

    public MySqlTransportadoraConsultas(string connectionString)
    {
        _dataSource = FonteDeDadosMySql.Criar(connectionString);
    }

    public async Task<ClienteComPedidos?> BuscarPedidosAsync(string cpf, CancellationToken cancellationToken)
    {
        var linhas = await ConsultarAsync(
            SelecionarPedidos, cpf, leitor => (Cliente: leitor.GetString("cliente"), Pedido: LerPedido(leitor)),
            cancellationToken);

        return linhas.Count == 0
            ? null
            : new ClienteComPedidos(linhas[0].Cliente, linhas.Select(linha => linha.Pedido).OfType<Pedido>().ToList());
    }

    public Task<IReadOnlyList<string>> ListarCidadesAsync(string uf, CancellationToken cancellationToken) =>
        ConsultarAsync(SelecionarCidades, uf, leitor => leitor.GetString("Cidade"), cancellationToken);

    public Task<IReadOnlyList<string>> ListarTodasAsCidadesAsync(CancellationToken cancellationToken) =>
        ConsultarAsync(SelecionarTodasAsCidades, valor: null, leitor => leitor.GetString("Cidade"), cancellationToken);

    /// <summary>A collation do banco ignora acentos e maiúsculas no nome da cidade.</summary>
    public Task<IReadOnlyList<Filial>> BuscarFiliaisAsync(string cidade, CancellationToken cancellationToken) =>
        ConsultarAsync(SelecionarFiliais, cidade, LerFilial, cancellationToken);

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();

    private async Task<IReadOnlyList<TLinha>> ConsultarAsync<TLinha>(
        string sql, string? valor, Func<MySqlDataReader, TLinha> lerLinha, CancellationToken cancellationToken)
    {
        await using var conexao = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexao);
        if (valor is not null)
            comando.Parameters.AddWithValue("@valor", valor);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);

        var linhas = new List<TLinha>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add(lerLinha(leitor));

        return linhas;
    }

    private static Pedido? LerPedido(MySqlDataReader leitor)
    {
        // O LEFT JOIN devolve uma linha vazia para o cliente sem pedidos.
        if (LerTexto(leitor, "descricao") is not { } descricao)
            return null;

        var statusDesde = leitor.GetOrdinal("data_modificacao");
        return new Pedido(
            descricao,
            LerTexto(leitor, "status"),
            leitor.IsDBNull(statusDesde) ? null : leitor.GetDateTime(statusDesde),
            LerTexto(leitor, "nome") is null ? null : LerFilial(leitor));
    }

    private static Filial LerFilial(MySqlDataReader leitor) => new(
        leitor.GetString("nome"),
        LerTexto(leitor, "Endereco"),
        LerTexto(leitor, "Cidade"),
        LerTexto(leitor, "UF"),
        LerHorario(leitor, "HoraAbertura"),
        LerHorario(leitor, "HoraFechamento"));

    private static string? LerTexto(MySqlDataReader leitor, string coluna)
    {
        var indice = leitor.GetOrdinal(coluna);
        return leitor.IsDBNull(indice) ? null : leitor.GetString(indice);
    }

    private static TimeSpan? LerHorario(MySqlDataReader leitor, string coluna)
    {
        var indice = leitor.GetOrdinal(coluna);
        return leitor.IsDBNull(indice) ? null : leitor.GetTimeSpan(indice);
    }
}
