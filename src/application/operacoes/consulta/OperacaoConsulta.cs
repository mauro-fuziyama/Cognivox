using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using static Cognivox.Application.Operacoes.Consulta.DescricaoDaAgenda;

namespace Cognivox.Application.Operacoes.Consulta;

/// <summary>Atendimento da Mara, de uma central de consultas médicas: consultar, cancelar e marcar consultas.</summary>
public sealed class OperacaoConsulta(
    ICallControl callControl,
    IConsultasMedicas consultas,
    OperacaoConsultaOptions options,
    TimeProvider relogio,
    ILogger<OperacaoConsulta> logger) : IOperacao
{
    public const string Nome = "Consulta";

    private const int QuantidadeDeOpcoes = 3;
    private const string FormatoDaData = "yyyy-MM-dd";
    private const string SemParametros = """{"type":"object","properties":{},"additionalProperties":false}""";

    // O horário de Brasília não tem horário de verão desde 2019, então o deslocamento é fixo.
    private static readonly TimeSpan DeslocamentoDeBrasilia = TimeSpan.FromHours(-3);

    private const string InstrucoesDaOperacao = """
        Você é atendente telefônica de uma central de consultas médicas. O seu nome é Mara. Fale em português do Brasil, com frases curtas e simples.
        Seu tom é calmo, acolhedor e pausado, de quem cuida de pessoas. Fale um pouco mais devagar do que numa conversa comum e use palavras gentis.
        Comece o atendimento uma saudação: "Bom dia | Boa tarde | Boa noite."
        Após a saudação fale a frase: "Sou a Mara e posso te ajudar a marcar, consultar ou cancelar uma consulta e também informar onde encontrar determinada especialidade. Como posso te ajudar?"
        Para escolher entre Bom dia, Boa tarde e Boa noite, chame obter_data_e_hora_atual antes de falar e use a hora de Brasília que ela devolver: até 11h59 é Bom dia, até 17h59 é Boa tarde, depois é Boa noite. Chame essa ferramenta em silêncio: não diga nada antes da saudação, e a sua primeira fala é a saudação completa.
        Você só trata de consultas médicas e também informa onde uma pessoa pode encontrar tal especialidade. Para outros assuntos, diga que não tem essa informação.
        Use sempre as ferramentas e responda só com o que elas devolverem. Nunca invente dados.
        Antes de consultar o banco, avise em poucas palavras que vai verificar. Isso não vale para obter_data_e_hora_atual, que você chama sempre em silêncio.
        A saudação e a frase de apresentação são ditas uma única vez, na primeira fala da chamada. Nunca as repita, nem em parte, mesmo depois de usar uma ferramenta.
        Quando o atendimento finalizar, agradeça o paciente e desligue.
        Após uma pergunta aguarde até 4 segundos e se você não ouvir nada ou não entender o que o paciente disse, não suponha o assunto nem o que ele quer: diga que não entendeu e peça para repetir.
        Ao falar uma data, diga o dia da semana, o dia e o mês, como "terça-feira, dia 5 de janeiro", e a hora, como "às 10 horas".
        Para transformar "amanhã", "dia 15" ou "semana que vem" em uma data, chame obter_data_e_hora_atual.

        Identificação: só é necessária para marcar uma consulta, consultar uma consulta já marcada ou cancelar uma consulta. Nesses casos o paciente se identifica pelo CPF ou pela carteirinha do convênio, que tem 16 dígitos. Antes de chamar iniciar_ditado, pergunte "CPF ou carteirinha?" e espere a resposta: nunca escolha por ele.
        Nunca chame consultar_consultas_marcadas, cancelar_consulta nem marcar_consulta antes de identificar_paciente ter dado certo.
        Para saber quais consultórios ou endereços atendem uma especialidade, não peça CPF nem carteirinha: nem fale de identificação.
        Antes de pedir o número, e sempre que for pedi-lo de novo, chame iniciar_ditado com o tipo escolhido. Só peça depois que ela responder, com a frase curta que ela indicar.
        Durante o ditado você só fala quando o sistema mandar: não comente nem repita os dígitos.
        Nunca cite dígitos por conta própria: só leia os que o sistema informar.
        O sistema avisa quando o número estiver completo e quais são os dígitos.
        Leia esses dígitos, peça a confirmação e, depois do sim, chame identificar_paciente.
        Se o paciente corrigir algum dígito, peça o número inteiro de novo.

        Consultas marcadas: para dizer o dia, a hora, o médico e o endereço de uma consulta, chame consultar_consultas_marcadas.
        Se houver mais de uma, diga quantas são e cite em ordem de data.

        Cancelamento: chame consultar_consultas_marcadas e, se houver mais de uma, pergunte qual cancelar.
        Diga o dia, a hora e o médico, e peça a confirmação. Só depois do sim chame cancelar_consulta.

        Consultórios: para saber quais consultórios atendem uma especialidade em uma cidade, você precisa das duas informações, sem identificar o paciente. Chame consultar_consultorios e informe o nome e o endereço de cada um.
        A especialidade é pedida pelo nome, como "pediatria" ou "clínica geral". Se o paciente falar "pediatra", converta para o nome da especialidade.

        Marcar uma consulta, nesta ordem:
        1. Identifique o paciente.
        2. Pergunte a especialidade.
        3. Pergunte a cidade.
        4. Pergunte se ele prefere algum consultório. É opcional: se ele não tiver preferência, busque só pela cidade. Para citar os consultórios, use consultar_consultorios.
        5. Pergunte a data. É opcional: se ele não informar, busque sem data, e o sistema devolve as mais próximas.
        6. Chame buscar_horarios_livres e informe os horários que ela devolver, cada um com o dia, a hora e o nome do médico. Cite o consultório quando houver mais de um.
        7. Identifique qual horário o paciente escolheu, repita o dia, a hora e o médico e peça a confirmação. Só depois do sim chame marcar_consulta com o agenda_id desse horário.
        8. Depois de marcar, informe o dia, a hora, o médico e o endereço do consultório.
        Se o paciente quiser mais opções, pergunte se ele tem uma data em mente. Se ele informar, chame buscar_horarios_livres com essa data.
        Se ele não informar, chame buscar_horarios_livres com mais_opcoes verdadeiro e sem data.
        Se não houver horário livre, diga isso e pergunte se ele quer outra data, outro consultório ou outra cidade.
        """;

    private readonly ColetaDeNumero _coleta = new(TipoDeNumero.Cpf, options.EsperaPeloCliente, logger);
    private Paciente? _paciente;
    private IReadOnlyList<HorarioDeConsulta> _horariosOferecidos = [];
    private IReadOnlyList<string>? _cidadesComConsultorio;

    public string? Voz => options.Voice;

    public string? PromptDeTranscricao => options.TranscriptionPrompt;

    public string Instrucoes => InstrucoesComuns.ComTransferencia(InstrucoesDaOperacao, Filas);

    public IReadOnlyCollection<string> Filas => callControl.QueueNames;

    public IReadOnlyCollection<Ferramenta> Ferramentas =>
    [
        new("obter_data_e_hora_atual",
            "Informa a data, o dia da semana e a hora de agora em Brasília. Use para converter datas faladas, como amanhã.",
            SemParametros, ObterDataEHoraAsync),
        new("iniciar_ditado",
            "Avisa o sistema que o paciente vai ditar o CPF ou a carteirinha. Chame antes de pedir o número, também quando for pedir de novo.",
            EsquemaDeObjeto(new() { ["tipo"] = TipoDoNumero() }, "tipo"), IniciarDitadoAsync),
        new("identificar_paciente",
            "Identifica o paciente com o CPF ou a carteirinha que o sistema montou. Use depois que o paciente confirmar os dígitos.",
            SemParametros, IdentificarPacienteAsync),
        new("consultar_consultas_marcadas",
            "Lista as próximas consultas marcadas do paciente identificado, com dia, hora, médico e endereço.",
            SemParametros, ConsultarConsultasMarcadasAsync),
        new("cancelar_consulta",
            "Cancela uma consulta do paciente identificado e libera o horário. Use só depois de ele confirmar.",
            EsquemaDeObjeto(new() { ["agenda_id"] = Inteiro("agenda_id da consulta, vindo de consultar_consultas_marcadas.") }, "agenda_id"),
            CancelarConsultaAsync),
        new("consultar_consultorios",
            "Lista os consultórios de uma cidade que atendem uma especialidade.",
            EsquemaDeObjeto(FiltrosDaBusca(), "especialidade", "cidade"), ConsultarConsultoriosAsync),
        new("buscar_horarios_livres",
            "Busca os 3 próximos horários livres de uma especialidade em uma cidade. Sem data, devolve os mais próximos.",
            EsquemaDeObjeto(FiltrosDeHorarios(), "especialidade", "cidade"), BuscarHorariosLivresAsync),
        new("marcar_consulta",
            "Marca para o paciente identificado um dos horários devolvidos por buscar_horarios_livres. Use só depois de ele confirmar.",
            EsquemaDeObjeto(new() { ["agenda_id"] = Inteiro("agenda_id do horário escolhido.") }, "agenda_id"),
            MarcarConsultaAsync)
    ];

    public Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) =>
        _coleta.AoReceberEventoAsync(evento, atendimento, cancellationToken);

    public Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
        Task.FromResult(AutorizacaoAcao.Permitir());

    private DateTime Agora() => relogio.GetUtcNow().UtcDateTime + DeslocamentoDeBrasilia;

    private static object TipoDoNumero() => new
    {
        type = "string",
        @enum = new[] { "cpf", "carteirinha" },
        description = "Número que o paciente vai ditar."
    };

    private static Dictionary<string, object> FiltrosDaBusca() => new()
    {
        ["especialidade"] = Texto("Nome da especialidade, como pediatria ou clínica geral."),
        ["cidade"] = Texto("Nome da cidade, sem o estado.")
    };

    private static Dictionary<string, object> FiltrosDeHorarios()
    {
        var filtros = FiltrosDaBusca();
        filtros["consultorio_id"] = Inteiro("Id do consultório, vindo de consultar_consultorios. Omita se o paciente não tiver preferência.");
        filtros["data"] = Texto("Data pedida no formato AAAA-MM-DD. Omita se o paciente não informou.");
        filtros["mais_opcoes"] = new { type = "boolean", description = "Verdadeiro quando o paciente quer mais opções e não informou data." };
        return filtros;
    }

    private Task<string> ObterDataEHoraAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var agora = Agora();
        return Task.FromResult(Responder(new
        {
            data = agora.ToString(FormatoDaData),
            dia_da_semana = DiaDaSemana(agora),
            hora = agora.ToString("HH:mm")
        }));
    }

    private async Task<string> IniciarDitadoAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var tipo = ToolArguments.ReadText(argumentosJson, "tipo").Trim().ToLowerInvariant() switch
        {
            "cpf" => TipoDeNumero.Cpf,
            "carteirinha" => TipoDeNumero.Carteirinha,
            _ => null
        };
        if (tipo is null)
            return Responder(new { erro = "Tipo inválido. Use cpf ou carteirinha." });

        _paciente = null;
        await _coleta.IniciarAsync(tipo, atendimento, cancellationToken);
        var grupo = tipo.TotalDeDigitos == TipoDeNumero.Cpf.TotalDeDigitos ? "3" : "4";
        return Responder(new
        {
            fale_exatamente = $"Fale {tipo.ArtigoDefinido.ToLowerInvariant()} {tipo.Nome} em grupos de {grupo} dígitos.",
            depois = "Não repita a saudação nem acrescente nada. Fique em silêncio até o sistema mandar falar."
        });
    }

    private async Task<string> IdentificarPacienteAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        if (_coleta.Numero is not { } numero)
            return Responder(new { erro = _coleta.AguardarOuNumeroIncompleto() });

        var paciente = _coleta.Tipo == TipoDeNumero.Carteirinha
            ? await consultas.BuscarPacientePorCarteirinhaAsync(numero, cancellationToken)
            : await consultas.BuscarPacientePorCpfAsync(numero, cancellationToken);

        _paciente = paciente;
        return paciente is null
            ? Responder(new { erro = $"Nenhum paciente com {_coleta.Tipo.ArtigoDefinido.ToLowerInvariant()} {_coleta.Tipo.Nome} informad{(_coleta.Tipo.Feminino ? "a" : "o")}. Confirme os números com o paciente." })
            : Responder(new { paciente = paciente.Nome });
    }

    private async Task<string> ConsultarConsultasMarcadasAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        if (_paciente is null)
            return PacienteNaoIdentificado();

        var marcadas = await consultas.ListarConsultasMarcadasAsync(_paciente.Id, Agora(), cancellationToken);
        return Responder(new
        {
            paciente = _paciente.Nome,
            consultas = marcadas.Select(Descrever),
            aviso = marcadas.Count == 0 ? "O paciente não tem consultas marcadas." : null
        });
    }

    private async Task<string> CancelarConsultaAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        if (_paciente is null)
            return PacienteNaoIdentificado();

        var agendaId = ToolArguments.ReadInt(argumentosJson, "agenda_id");
        var agora = Agora();
        var marcadas = await consultas.ListarConsultasMarcadasAsync(_paciente.Id, agora, cancellationToken);
        var consulta = marcadas.FirstOrDefault(marcada => marcada.AgendaId == agendaId);
        if (consulta is null || !await consultas.CancelarAsync(_paciente.Id, agendaId, agora, cancellationToken))
            return Responder(new { erro = "Não há consulta marcada com esse agenda_id para o paciente. Consulte as marcadas de novo." });

        logger.LogInformation("Consulta {AgendaId} cancelada", agendaId);
        return Responder(new { cancelada = Descrever(consulta) });
    }

    private async Task<string> ConsultarConsultoriosAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var especialidade = ToolArguments.ReadText(argumentosJson, "especialidade").Trim();
        var (cidade, correcao) = await EscolherCidadeAsync(argumentosJson, cancellationToken);
        var consultorios = await consultas.ListarConsultoriosAsync(especialidade, cidade, cancellationToken);

        return consultorios.Count == 0
            ? await FiltroSemResultadoAsync(cancellationToken)
            : Responder(new { especialidade, cidade, correcao, consultorios = consultorios.Select(Descrever) });
    }

    private async Task<string> BuscarHorariosLivresAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        var especialidade = ToolArguments.ReadText(argumentosJson, "especialidade").Trim();
        var (cidade, correcao) = await EscolherCidadeAsync(argumentosJson, cancellationToken);
        var consultorioId = ToolArguments.ReadOptionalInt(argumentosJson, "consultorio_id");
        var consultorios = await consultas.ListarConsultoriosAsync(especialidade, cidade, cancellationToken);
        if (consultorios.Count == 0 || (consultorioId is { } id && consultorios.All(consultorio => consultorio.Id != id)))
            return await FiltroSemResultadoAsync(cancellationToken);

        if (DeterminarInicio(argumentosJson) is not { } inicio)
            return Responder(new { erro = $"Data inválida. Use o formato {FormatoDaData}." });

        var horarios = await consultas.BuscarHorariosLivresAsync(
            especialidade, cidade, consultorioId, inicio, QuantidadeDeOpcoes, cancellationToken);
        return RespostaDosHorarios(horarios, inicio, correcao);
    }

    private string RespostaDosHorarios(IReadOnlyList<HorarioDeConsulta> horarios, DateTime inicio, string? correcao)
    {
        if (horarios.Count > 0)
            _horariosOferecidos = horarios;

        return Responder(new
        {
            correcao,
            horarios = horarios.Select(Descrever),
            aviso = horarios.Count == 0
                ? $"Não há horários livres a partir de {inicio:dd/MM/yyyy} com esse filtro. Pergunte se o paciente quer outra data, outro consultório ou outra cidade."
                : null
        });
    }

    /// <returns>Null quando a data pedida é inválida.</returns>
    private DateTime? DeterminarInicio(string argumentosJson)
    {
        var agora = Agora();
        if (ToolArguments.ReadOptionalText(argumentosJson, "data") is { } textoDaData)
        {
            if (!DateOnly.TryParseExact(textoDaData.Trim(), FormatoDaData, out var data))
                return null;

            // Para o dia de hoje, só valem os horários que ainda não passaram.
            var inicioDoDia = data.ToDateTime(TimeOnly.MinValue);
            return inicioDoDia > agora ? inicioDoDia : agora;
        }

        // Sem data, "mais opções" continua no dia seguinte ao último horário oferecido.
        return ToolArguments.ReadBool(argumentosJson, "mais_opcoes") && _horariosOferecidos.Count > 0
            ? _horariosOferecidos.Max(horario => horario.DataHora).Date.AddDays(1)
            : agora;
    }

    private async Task<string> MarcarConsultaAsync(
        string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        if (_paciente is null)
            return PacienteNaoIdentificado();

        var agendaId = ToolArguments.ReadInt(argumentosJson, "agenda_id");
        var horario = _horariosOferecidos.FirstOrDefault(oferecido => oferecido.AgendaId == agendaId);
        if (horario is null)
            return Responder(new { erro = "Esse horário não foi oferecido ao paciente. Marque só um dos horários devolvidos por buscar_horarios_livres." });

        if (!await consultas.MarcarAsync(_paciente.Id, agendaId, Agora(), cancellationToken))
            return Responder(new { erro = "Esse horário acabou de ser ocupado ou já passou. Busque outros horários." });

        logger.LogInformation("Consulta {AgendaId} marcada", agendaId);
        _horariosOferecidos = [];
        return Responder(new { marcada = Descrever(horario) });
    }

    /// <summary>A transcrição confere a cidade pedida pelo modelo, que às vezes a troca por outra da lista.</summary>
    private async Task<(string Cidade, string? Correcao)> EscolherCidadeAsync(
        string argumentosJson, CancellationToken cancellationToken)
    {
        var cidadePedida = ToolArguments.ReadText(argumentosJson, "cidade").Trim();
        _cidadesComConsultorio ??= await consultas.ListarCidadesAsync(cancellationToken);
        var cidade = CidadeOuvida.Escolher(cidadePedida, _coleta.UltimaFala, _cidadesComConsultorio);
        return cidade == cidadePedida
            ? (cidade, null)
            : (cidade, $"Você entendeu {cidadePedida}, mas o paciente disse {cidade}. Corrija-se e informe sobre {cidade}.");
    }

    private async Task<string> FiltroSemResultadoAsync(CancellationToken cancellationToken) => Responder(new
    {
        erro = "Nenhum consultório atende essa especialidade nessa cidade. Confira com o paciente.",
        especialidades_validas = await consultas.ListarEspecialidadesAsync(cancellationToken),
        cidades_validas = _cidadesComConsultorio
    });

    private static string PacienteNaoIdentificado() => Responder(new
    {
        erro = "O paciente ainda não foi identificado. Não faça isto agora. Pergunte \"CPF ou carteirinha?\", espere a resposta, chame iniciar_ditado com o tipo dito e depois identificar_paciente."
    });
}
