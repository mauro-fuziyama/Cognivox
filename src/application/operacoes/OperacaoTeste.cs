using System.Text.Encodings.Web;
using System.Text.Json;
using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Application.Operacoes;

/// <summary>Atendimento de uma transportadora: situação de pedidos e informações das filiais.</summary>
public sealed class OperacaoTeste(ICallControl callControl, ITransportadoraConsultas consultas) : IOperacao
{
    public const string Nome = "Teste";

    private const int DigitosDoCpf = 11;

    private const string InstrucoesDaOperacao = """
        Você é atendente telefônico de uma transportadora. Fale em português do Brasil, com frases curtas.
        Você só informa sobre pedidos e filiais. Para outros assuntos, diga que não tem essa informação.
        Use sempre as ferramentas e responda só com o que elas devolverem. Nunca invente dados.
        Antes de consultar, avise em poucas palavras que vai verificar.

        Pedidos: peça o CPF, repita os números para o cliente confirmar e só então consulte.
        Se houver mais de um pedido, diga quantos são e cite primeiro o de status mais recente.
        Informe o status e a filial em que o pedido está neste momento.

        Filiais: para saber em quais cidades há filial, você precisa do estado.
        Para endereço ou horário de atendimento, você precisa da cidade.
        As filiais funcionam de segunda a sexta-feira, no horário informado pela consulta.
        """;

    // Os acentos vão sem escape: o texto fica menor e mais claro para o modelo.
    private static readonly JsonSerializerOptions FormatoDaResposta =
        new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string Instrucoes => InstrucoesComuns.ComTransferencia(InstrucoesDaOperacao, Filas);

    public IReadOnlyCollection<string> Filas => callControl.QueueNames;

    public IReadOnlyCollection<Ferramenta> Ferramentas =>
    [
        new("consultar_pedidos",
            "Consulta os pedidos de um cliente pelo CPF. Use depois que o cliente confirmar o CPF.",
            EsquemaDeTexto("cpf", "Os 11 dígitos do CPF."),
            ConsultarPedidosAsync),
        new("listar_cidades_com_filial",
            "Lista as cidades de um estado em que a empresa tem filial.",
            EsquemaDeTexto("uf", "Sigla do estado com duas letras, como MG."),
            ListarCidadesAsync),
        new("consultar_filiais",
            "Consulta endereço e horário de atendimento das filiais de uma cidade.",
            EsquemaDeTexto("cidade", "Nome da cidade, sem o estado."),
            ConsultarFiliaisAsync)
    ];

    public Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
        Task.FromResult(AutorizacaoAcao.Permitir());

    private async Task<string> ConsultarPedidosAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var cpf = string.Concat(ToolArguments.ReadText(argumentosJson, "cpf").Where(char.IsAsciiDigit));
        if (cpf.Length != DigitosDoCpf)
            return Responder(new { erro = "O CPF precisa ter 11 dígitos. Peça para o cliente repetir." });

        var cliente = await consultas.BuscarPedidosAsync(cpf, cancellationToken);
        return cliente is null
            ? Responder(new { erro = "Nenhum cliente com esse CPF. Confirme os números com o cliente." })
            : Responder(new { cliente = cliente.Nome, pedidos = cliente.Pedidos.Select(DescreverPedido) });
    }

    private async Task<string> ListarCidadesAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var uf = ToolArguments.ReadText(argumentosJson, "uf").Trim();
        var cidades = await consultas.ListarCidadesAsync(uf, cancellationToken);
        return Responder(new { uf, cidades });
    }

    private async Task<string> ConsultarFiliaisAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var cidade = ToolArguments.ReadText(argumentosJson, "cidade").Trim();
        var filiais = await consultas.BuscarFiliaisAsync(cidade, cancellationToken);
        return Responder(new { cidade, filiais = filiais.Select(DescreverFilial) });
    }

    private static object DescreverPedido(Pedido pedido) => new
    {
        descricao = pedido.Descricao,
        status = pedido.Status,
        status_desde = pedido.StatusDesde?.ToString("dd/MM/yyyy HH:mm"),
        filial_atual = pedido.FilialAtual is { } filial ? DescreverFilial(filial) : null
    };

    private static object DescreverFilial(Filial filial) => new
    {
        nome = filial.Nome,
        endereco = filial.Endereco,
        cidade = filial.Cidade,
        uf = filial.Uf,
        abre = filial.HoraAbertura?.ToString(@"hh\:mm"),
        fecha = filial.HoraFechamento?.ToString(@"hh\:mm")
    };

    private static string EsquemaDeTexto(string nome, string descricao) => JsonSerializer.Serialize(new
    {
        type = "object",
        properties = new Dictionary<string, object> { [nome] = new { type = "string", description = descricao } },
        required = new[] { nome },
        additionalProperties = false
    });

    private static string Responder(object resposta) => JsonSerializer.Serialize(resposta, FormatoDaResposta);
}
