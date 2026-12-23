using Cognivox.Application.Operacoes.Uteis;
using Cognivox.Application.Operacoes;
using Cognivox.Application.Operacoes.Transportadora;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Enums;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cognivox.Tests;

public class OperacaoTransportadoraTests
{
    private static readonly Filial Uberlandia = new(
        "Filial Uberlândia", "Rodovia do Contorno, 292", "Uberlândia", "MG", TimeSpan.FromHours(8), TimeSpan.FromHours(18));

    private readonly ConsultasSimuladas _consultas = new();
    private readonly AtendimentoSimulado _atendimento = new();
    private readonly OperacaoTransportadora _operacao;

    public OperacaoTransportadoraTests() => _operacao = new OperacaoTransportadora(
        callControl: null!, _consultas,
        new OperacaoTransportadoraOptions { EsperaPeloCliente = TimeSpan.FromMilliseconds(150) },
        NullLogger<OperacaoTransportadora>.Instance);

    [Fact]
    public async Task CPF_ditado_em_pedacos_e_montado_pela_transcricao()
    {
        // Falas da chamada real em que o modelo juntou os dígitos errado.
        await FalarAsync("CPF sete seis três.", "sete seis cinco.", "cinco seis nove.");
        Assert.Contains("9 dígitos", await ExecutarAsync("consultar_pedidos", "{}"));
        Assert.Null(_consultas.CpfConsultado);

        await FalarAsync("cinco sete.");
        Assert.Contains("sete, seis, três, sete, seis, cinco, cinco, seis, nove, cinco, sete", Assert.Single(_atendimento.Orientacoes));

        await FalarAsync("Sim, está certo.");
        var resposta = await ExecutarAsync("consultar_pedidos", "{}");
        Assert.Equal("76376556957", _consultas.CpfConsultado);
        Assert.Contains("Maria", resposta);
        Assert.Contains("\"status\":\"Saiu para entrega\"", resposta);
        Assert.Contains("\"status_desde\":\"20/12/2026 09:30\"", resposta);
    }

    [Fact]
    public async Task CPF_ditado_em_tres_falas_por_extenso_e_montado_inteiro()
    {
        // Falas da chamada real em que o modelo ouviu "530, 978 e 0404".
        await FalarAsync("cinco três zero.", "nove sete oito.", "nove zero nove zero quatro.");

        Assert.Contains("cinco, três, zero, nove, sete, oito, nove, zero, nove, zero, quatro", Assert.Single(_atendimento.Orientacoes));
        await ExecutarAsync("consultar_pedidos", "{}");
        Assert.Equal("53097890904", _consultas.CpfConsultado);
    }

    [Fact]
    public async Task Resposta_automatica_fica_desligada_durante_o_ditado_e_volta_com_o_CPF_completo()
    {
        await ExecutarAsync("iniciar_ditado_do_cpf", "{}");
        Assert.Equal([false], _atendimento.RespostaAutomatica);

        await FalarAsync("cinco três zero.", "nove sete oito.");
        Assert.Equal([false], _atendimento.RespostaAutomatica);

        await FalarAsync("nove zero nove zero quatro.");
        Assert.Equal([false, true], _atendimento.RespostaAutomatica);
        Assert.Contains("O CPF está completo", Assert.Single(_atendimento.Orientacoes));
    }

    [Fact]
    public async Task Novo_ditado_descarta_os_digitos_do_anterior()
    {
        await ExecutarAsync("iniciar_ditado_do_cpf", "{}");
        await FalarAsync("cinco três zero.");
        await ExecutarAsync("iniciar_ditado_do_cpf", "{}");

        Assert.Contains("0 dígitos", await ExecutarAsync("consultar_pedidos", "{}"));
    }

    [Fact]
    public async Task Cliente_em_silencio_no_ditado_recebe_a_pergunta_depois_da_espera()
    {
        await ExecutarAsync("iniciar_ditado_do_cpf", "{}");
        await FalarAsync("cinco três zero.");

        await Task.Delay(TimeSpan.FromMilliseconds(600));
        Assert.Contains("silêncio", Assert.Single(_atendimento.Orientacoes));
        Assert.Contains("3 dígitos", _atendimento.Orientacoes[0]);
    }

    [Fact]
    public async Task Cliente_que_volta_a_falar_cancela_a_pergunta_de_silencio()
    {
        await ExecutarAsync("iniciar_ditado_do_cpf", "{}");
        await _operacao.AoReceberEventoAsync(new RespostaEncerrada(SituacaoResposta.Concluida), _atendimento, CancellationToken.None);
        await _operacao.AoReceberEventoAsync(new ClienteComecouAFalar(), _atendimento, CancellationToken.None);

        await Task.Delay(TimeSpan.FromMilliseconds(600));
        Assert.Empty(_atendimento.Orientacoes);
    }

    [Fact]
    public async Task Sem_ditado_o_silencio_do_cliente_nao_faz_o_modelo_falar()
    {
        await _operacao.AoReceberEventoAsync(new RespostaEncerrada(SituacaoResposta.Concluida), _atendimento, CancellationToken.None);

        await Task.Delay(TimeSpan.FromMilliseconds(600));
        Assert.Empty(_atendimento.Orientacoes);
    }

    [Theory]
    [InlineData("995-901-858-00.", "O CPF está completo: nove, nove, cinco")]
    [InlineData("995-901", "6 dígitos ouvidos")]
    [InlineData("Só um momento.", "0 dígitos ouvidos")]
    public async Task Consulta_pedida_antes_da_transcricao_espera_por_ela(string fala, string orientacao)
    {
        // Na chamada real, o modelo pediu a consulta antes de a transcrição do CPF chegar.
        await _operacao.AoReceberEventoAsync(new ClienteComecouAFalar(), _atendimento, CancellationToken.None);
        Assert.Contains("um momento", await ExecutarAsync("consultar_pedidos", "{}"));
        Assert.Empty(_atendimento.Orientacoes);

        await FalarAsync(fala);
        Assert.Contains(orientacao, Assert.Single(_atendimento.Orientacoes));
        Assert.Null(_consultas.CpfConsultado);
    }

    [Fact]
    public async Task CPF_que_nao_confere_e_pedido_de_novo_e_pode_ser_refeito()
    {
        await FalarAsync("763 765 569 58");
        Assert.Contains("não formam um CPF válido", Assert.Single(_atendimento.Orientacoes));
        Assert.Contains("ainda não está completo", await ExecutarAsync("consultar_pedidos", "{}"));

        await FalarAsync("763", "não, espera um momento", "763 765", "569 57");
        Assert.Contains("O CPF está completo", _atendimento.Orientacoes[^1]);

        await FalarAsync("111.444.777-35");
        Assert.Contains("Nenhum cliente", await ExecutarAsync("consultar_pedidos", "{}"));
        Assert.Equal("11144477735", _consultas.CpfConsultado);
    }

    [Fact]
    public async Task Cidade_trocada_pelo_modelo_e_corrigida_pela_transcricao()
    {
        // Falas da chamada real em que o modelo entendeu Ipatinga.
        await FalarAsync("Betim, me fala de Betim.");
        var resposta = await ExecutarAsync("consultar_filiais", """{"cidade":"Ipatinga"}""");

        Assert.Equal("Betim", _consultas.CidadeConsultada);
        Assert.Contains("o cliente disse Betim", resposta);

        // Na fala seguinte, ainda sem transcrição, vale a cidade pedida pelo modelo.
        await _operacao.AoReceberEventoAsync(new ClienteComecouAFalar(), _atendimento, CancellationToken.None);
        await ExecutarAsync("consultar_filiais", """{"cidade":"Ipatinga"}""");
        Assert.Equal("Ipatinga", _consultas.CidadeConsultada);
    }

    [Theory]
    [InlineData("Ipatinga", "Quero a de ipatinga", "Ipatinga")]
    [InlineData("Betim", "sim, essa mesma", "Betim")]
    [InlineData("Uberlândia", "Betim ou Ipatinga?", "Uberlândia")]
    [InlineData("Rio Preto", "Sao Jose do Rio Preto, por favor", "São José do Rio Preto")]
    public void Cidade_so_e_trocada_quando_a_transcricao_e_clara(string pedida, string fala, string esperada) =>
        Assert.Equal(esperada, CidadeOuvida.Escolher(
            pedida, fala, ["Betim", "Ipatinga", "São José do Rio Preto", "Uberlândia"]));

    [Theory]
    [InlineData("763.765.569-57", "76376556957")]
    [InlineData("setecentos e sessenta e três, meia cinco, cinquenta e sete", "7636557")]
    [InlineData("sete e seis, quinhentos e nove, dezoito", "7650918")]
    [InlineData("cento e vinte, cem, zero zero", "12010000")]
    [InlineData("só um momento", "")]
    [InlineData("quero saber de um pedido", "")]
    public void Digitos_sao_extraidos_da_fala(string fala, string esperado) =>
        Assert.Equal(esperado, DigitosFalados.Extrair(fala));

    [Fact]
    public async Task Filiais_informam_cidades_endereco_e_horario()
    {
        Assert.Contains("[\"Uberlândia\"]", await ExecutarAsync("listar_cidades_com_filial", """{"uf":"MG"}"""));

        var filiais = await ExecutarAsync("consultar_filiais", """{"cidade":"Uberlândia"}""");
        Assert.Contains("Rodovia do Contorno, 292", filiais);
        Assert.Contains("\"abre\":\"08:00\",\"fecha\":\"18:00\"", filiais);
    }

    private Task<string> ExecutarAsync(string ferramenta, string argumentosJson) =>
        _operacao.Ferramentas.Single(candidata => candidata.Nome == ferramenta)
            .Executar(argumentosJson, _atendimento, CancellationToken.None);

    private async Task FalarAsync(params string[] falas)
    {
        foreach (var fala in falas)
            await _operacao.AoReceberEventoAsync(new FalaDoCliente(fala), _atendimento, CancellationToken.None);
    }

    private sealed class AtendimentoSimulado : IAtendimento
    {
        public List<string> Orientacoes { get; } = [];
        public List<bool> RespostaAutomatica { get; } = [];

        public string NumeroDiscado => "9000";

        public Task FalarAsync(string orientacao, CancellationToken cancellationToken)
        {
            lock (Orientacoes)
                Orientacoes.Add(orientacao);
            return Task.CompletedTask;
        }

        public Task ResponderAutomaticamenteAsync(bool ativa, CancellationToken cancellationToken)
        {
            RespostaAutomatica.Add(ativa);
            return Task.CompletedTask;
        }

        public Task TransferirParaFilaAsync(string fila, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task EncerrarAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task EnviarDtmfAsync(string digitos, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task MudarInstrucoesAsync(string instrucoes, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task IncluirNoContextoAsync(string informacao, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class ConsultasSimuladas : ITransportadoraConsultas
    {
        public string? CpfConsultado { get; private set; }

        public Task<ClienteComPedidos?> BuscarPedidosAsync(string cpf, CancellationToken cancellationToken)
        {
            CpfConsultado = cpf;
            var pedido = new Pedido("Encomenda", "Saiu para entrega", new DateTime(2026, 12, 20, 9, 30, 0), Uberlandia);
            return Task.FromResult(cpf == "76376556957" ? new ClienteComPedidos("Maria", [pedido]) : null);
        }

        public Task<IReadOnlyList<string>> ListarCidadesAsync(string uf, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(uf == "MG" ? ["Uberlândia"] : []);

        public Task<IReadOnlyList<string>> ListarTodasAsCidadesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(["Betim", "Ipatinga", "São José do Rio Preto", "Uberlândia"]);

        public Task<IReadOnlyList<Filial>> BuscarFiliaisAsync(string cidade, CancellationToken cancellationToken)
        {
            CidadeConsultada = cidade;
            return Task.FromResult<IReadOnlyList<Filial>>([Uberlandia]);
        }

        public string? CidadeConsultada { get; private set; }
    }
}
