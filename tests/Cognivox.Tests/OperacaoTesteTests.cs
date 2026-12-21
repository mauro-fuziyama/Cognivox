using Cognivox.Application.Operacoes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Tests;

public class OperacaoTesteTests
{
    private static readonly Filial Uberlandia = new(
        "Filial Uberlândia", "Rodovia do Contorno, 292", "Uberlândia", "MG", TimeSpan.FromHours(8), TimeSpan.FromHours(18));

    private readonly ConsultasSimuladas _consultas = new();

    [Fact]
    public async Task Pedidos_sao_consultados_com_o_CPF_so_em_digitos()
    {
        var resposta = await ExecutarAsync("consultar_pedidos", """{"cpf":"111.222.333-44"}""");

        Assert.Equal("11122233344", _consultas.CpfConsultado);
        Assert.Contains("Maria", resposta);
        Assert.Contains("\"status\":\"Saiu para entrega\"", resposta);
        Assert.Contains("\"status_desde\":\"20/12/2026 09:30\"", resposta);
        Assert.Contains("Filial Uberlândia", resposta);
    }

    [Theory]
    [InlineData("1234", "11 dígitos", false)]
    [InlineData("99999999999", "Nenhum cliente", true)]
    public async Task CPF_invalido_ou_desconhecido_e_explicado_ao_modelo(string cpf, string expected, bool queriesDatabase)
    {
        var resposta = await ExecutarAsync("consultar_pedidos", $$"""{"cpf":"{{cpf}}"}""");

        Assert.Contains(expected, resposta);
        Assert.Equal(queriesDatabase, _consultas.CpfConsultado is not null);
    }

    [Fact]
    public async Task Filiais_informam_cidades_endereco_e_horario()
    {
        Assert.Contains("[\"Uberlândia\"]", await ExecutarAsync("listar_cidades_com_filial", """{"uf":"MG"}"""));

        var filiais = await ExecutarAsync("consultar_filiais", """{"cidade":"Uberlândia"}""");
        Assert.Contains("Rodovia do Contorno, 292", filiais);
        Assert.Contains("\"abre\":\"08:00\",\"fecha\":\"18:00\"", filiais);
    }

    private Task<string> ExecutarAsync(string ferramenta, string argumentosJson)
    {
        var operacao = new OperacaoTeste(callControl: null!, _consultas);
        return operacao.Ferramentas.Single(candidata => candidata.Nome == ferramenta)
            .Executar(argumentosJson, null!, CancellationToken.None);
    }

    private sealed class ConsultasSimuladas : ITransportadoraConsultas
    {
        public string? CpfConsultado { get; private set; }

        public Task<ClienteComPedidos?> BuscarPedidosAsync(string cpf, CancellationToken cancellationToken)
        {
            CpfConsultado = cpf;
            var pedido = new Pedido("Encomenda", "Saiu para entrega", new DateTime(2026, 12, 20, 9, 30, 0), Uberlandia);
            return Task.FromResult(cpf == "11122233344" ? new ClienteComPedidos("Maria", [pedido]) : null);
        }

        public Task<IReadOnlyList<string>> ListarCidadesAsync(string uf, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(uf == "MG" ? ["Uberlândia"] : []);

        public Task<IReadOnlyList<Filial>> BuscarFiliaisAsync(string cidade, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Filial>>([Uberlandia]);
    }
}
