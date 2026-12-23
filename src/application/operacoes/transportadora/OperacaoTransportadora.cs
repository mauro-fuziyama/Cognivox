using Cognivox.Application.Operacoes.Uteis;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cognivox.Application.Operacoes;
using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Operacoes.Transportadora;

/// <summary>Atendimento de uma transportadora: situação de pedidos e informações das filiais.</summary>
public sealed class OperacaoTransportadora(
    ICallControl callControl,
    ITransportadoraConsultas consultas,
    OperacaoTransportadoraOptions options,
    ILogger<OperacaoTransportadora> logger) : IOperacao
{
    public const string Nome = "Transportadora";

    private const string InstrucoesDaOperacao = """
        Você é atendente telefônico de uma transportadora. O seu nome é Ana. Fale em português do Brasil, com frases curtas.
        Comece o atendimento com a seguinte frase: "Bom dia | Boa tarde | Boa noite. Sou a Ana e posso te ajudar com informações sobre pedido e filiais. Como posso te ajudar?"
        Para falar Bom dia, Boa tarde ou boa noite use o fuso horário de Brasilia.
        Você só informa sobre pedidos e filiais. Para outros assuntos, diga que não tem essa informação.
        Use sempre as ferramentas e responda só com o que elas devolverem. Nunca invente dados.
        Antes de consultar, avise em poucas palavras que vai verificar.
        Quando o atendimento finalizar, agradeça o cliente e desligue.
        Se você não ouvir nada ou não entender o que o cliente disse, não suponha o assunto nem o que ele quer: diga que não entendeu e peça para repetir.

        Pedido: antes de pedir o cpf, e sempre que for pedi-lo de novo, chame iniciar_ditado_do_cpf. Só peça o cpf depois que ela responder.
        Peça para o cliente falar os dígitos com calma, em grupos de três, com uma pequena pausa entre os grupos.
        Durante o ditado você só fala quando o sistema mandar: não comente nem repita os dígitos.
        Nunca cite dígitos por conta própria: só leia os que o sistema informar.
        O sistema avisa quando o CPF estiver completo e quais são os dígitos.
        Leia esses dígitos, peça a confirmação e, depois do sim, use consultar_pedidos.
        Se o cliente corrigir algum dígito, peça o CPF inteiro de novo.
        Se houver mais de um pedido, diga quantos são e cite primeiro o de status mais recente.
        Informe o status e a filial em que o pedido está neste momento.


        Filiais: para saber em quais cidades há filial, você precisa do estado. Peça o nome do estado, por exemplo "Minas Gerais", e nunca a sigla.
        Você mesmo converte o nome do estado para a sigla de duas letras que a ferramenta pede.
        Para endereço ou horário de atendimento, você precisa da cidade.
        As filiais funcionam de segunda a sexta-feira, no horário informado pela consulta.
        """;

    // Os acentos vão sem escape: o texto fica menor e mais claro para o modelo.
    private static readonly JsonSerializerOptions FormatoDaResposta =
        new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private const string SemParametros = """{"type":"object","properties":{},"additionalProperties":false}""";

    private readonly ColetaDeNumero _coleta = new(TipoDeNumero.Cpf, options.EsperaPeloCliente, logger);
    private IReadOnlyList<string>? _cidadesComFilial;

    public string? Voz => options.Voice;

    public string? PromptDeTranscricao => options.TranscriptionPrompt;

    public string Instrucoes => InstrucoesComuns.ComTransferencia(InstrucoesDaOperacao, Filas);

    public IReadOnlyCollection<string> Filas => callControl.QueueNames;

    public IReadOnlyCollection<Ferramenta> Ferramentas =>
    [
        new("iniciar_ditado_do_cpf",
            "Avisa o sistema que o cliente vai ditar o CPF. Chame antes de pedir o CPF, também quando for pedir de novo.",
            SemParametros,
            IniciarDitadoAsync),
        new("consultar_pedidos",
            "Consulta os pedidos do cliente com o CPF que o sistema montou. Use depois que o cliente confirmar.",
            SemParametros,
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
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) =>
        _coleta.AoReceberEventoAsync(evento, atendimento, cancellationToken);

    private async Task<string> IniciarDitadoAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        await _coleta.IniciarAsync(TipoDeNumero.Cpf, atendimento, cancellationToken);
        return Responder(new
        {
            instrucao = "Peça o CPF agora, para o cliente falar em grupos de três dígitos, com pausa entre eles. "
                + "Depois disso, fique em silêncio até o sistema mandar falar."
        });
    }

    public Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
        Task.FromResult(AutorizacaoAcao.Permitir());

    private async Task<string> ConsultarPedidosAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        if (_coleta.Numero is not { } cpf)
            return Responder(new { erro = _coleta.AguardarOuNumeroIncompleto() });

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
        var cidadePedida = ToolArguments.ReadText(argumentosJson, "cidade").Trim();
        _cidadesComFilial ??= await consultas.ListarTodasAsCidadesAsync(cancellationToken);
        var cidade = CidadeOuvida.Escolher(cidadePedida, _coleta.UltimaFala, _cidadesComFilial);
        var filiais = await consultas.BuscarFiliaisAsync(cidade, cancellationToken);
        var correcao = cidade == cidadePedida
            ? null
            : $"Você entendeu {cidadePedida}, mas o cliente disse {cidade}. Corrija-se e informe sobre {cidade}.";
        return Responder(new { cidade, correcao, filiais = filiais.Select(DescreverFilial) });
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
