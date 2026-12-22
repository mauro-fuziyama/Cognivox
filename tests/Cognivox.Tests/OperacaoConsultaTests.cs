using Cognivox.Application.Operacoes.Consulta;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cognivox.Tests;

public class OperacaoConsultaTests
{
    // 2026-12-30 12:00 em Brasília (15:00 UTC).
    private static readonly DateTime Agora = new(2026, 12, 30, 12, 0, 0);

    private static readonly Consultorio Centro = new(1, "Clínica Saúde Centro BH", "Avenida Afonso Pena, 1500", "Centro", "Belo Horizonte", "MG");

    private readonly ConsultasSimuladas _consultas = new();
    private readonly AtendimentoSimulado _atendimento = new();
    private readonly OperacaoConsulta _operacao;

    public OperacaoConsultaTests() => _operacao = new OperacaoConsulta(
        callControl: null!, _consultas,
        new OperacaoConsultaOptions { EsperaPeloCliente = TimeSpan.FromMilliseconds(150) },
        new RelogioFixo(new DateTimeOffset(2026, 12, 30, 15, 0, 0, TimeSpan.Zero)),
        NullLogger<OperacaoConsulta>.Instance);

    [Fact]
    public async Task Data_e_hora_atuais_sao_as_de_Brasilia()
    {
        var resposta = await ExecutarAsync("obter_data_e_hora_atual", "{}");

        Assert.Contains("\"data\":\"2026-12-30\"", resposta);
        Assert.Contains("\"dia_da_semana\":\"quarta-feira\"", resposta);
        Assert.Contains("\"hora\":\"12:00\"", resposta);
    }

    [Fact]
    public async Task Paciente_e_identificado_pelo_CPF_ditado()
    {
        await IdentificarPorCpfAsync();

        Assert.Equal("12345678909", _consultas.CpfConsultado);
        Assert.Equal([false, true], _atendimento.RespostaAutomatica);
    }

    [Fact]
    public async Task Paciente_e_identificado_pela_carteirinha_de_16_digitos_ditada_em_pedacos()
    {
        await ExecutarAsync("iniciar_ditado", """{"tipo":"carteirinha"}""");
        await FalarAsync("cinco nove dois quatro", "quatro nove um cinco", "quatro um quatro quatro", "seis oito três dois");

        Assert.Contains("A carteirinha está completa", Assert.Single(_atendimento.Orientacoes));
        var resposta = await ExecutarAsync("identificar_paciente", "{}");

        Assert.Equal("5924491541446832", _consultas.CarteirinhaConsultada);
        Assert.Contains("Maria", resposta);
    }

    [Fact]
    public async Task Sem_identificacao_consultar_cancelar_e_marcar_sao_negados()
    {
        foreach (var (ferramenta, argumentos) in new[]
        {
            ("consultar_consultas_marcadas", "{}"), ("cancelar_consulta", """{"agenda_id":1}"""),
            ("marcar_consulta", """{"agenda_id":1}""")
        })
            Assert.Contains("ainda não foi identificado", await ExecutarAsync(ferramenta, argumentos));

        Assert.Empty(_consultas.Marcadas);
    }

    [Fact]
    public async Task Consultas_marcadas_informam_dia_hora_medico_e_endereco()
    {
        await IdentificarPorCpfAsync();
        _consultas.Agendas.Add(Horario(10, 2027, 1, 5, 10, paciente: 7));

        var resposta = await ExecutarAsync("consultar_consultas_marcadas", "{}");

        Assert.Contains("\"data\":\"05/01/2027\"", resposta);
        Assert.Contains("\"dia_da_semana\":\"terça-feira\"", resposta);
        Assert.Contains("\"hora\":\"10:00\"", resposta);
        Assert.Contains("Dr. Teste 10", resposta);
        Assert.Contains("Avenida Afonso Pena, 1500", resposta);
    }

    [Fact]
    public async Task Cancelar_libera_o_horario_so_de_consulta_do_paciente()
    {
        await IdentificarPorCpfAsync();
        _consultas.Agendas.Add(Horario(10, 2027, 1, 5, 10, paciente: 7));
        _consultas.Agendas.Add(Horario(11, 2027, 1, 5, 11, paciente: 8));

        Assert.Contains("\"erro\"", await ExecutarAsync("cancelar_consulta", """{"agenda_id":11}"""));
        Assert.Equal(8, _consultas.Agendas.Single(agenda => agenda.Horario.AgendaId == 11).Paciente);

        Assert.Contains("\"cancelada\"", await ExecutarAsync("cancelar_consulta", """{"agenda_id":10}"""));
        Assert.Null(_consultas.Agendas.Single(agenda => agenda.Horario.AgendaId == 10).Paciente);
    }

    [Fact]
    public async Task Consultorios_sao_listados_por_especialidade_e_cidade()
    {
        var resposta = await ExecutarAsync("consultar_consultorios", """{"especialidade":"pediatria","cidade":"Belo Horizonte"}""");

        Assert.Contains("Clínica Saúde Centro BH", resposta);
    }

    [Fact]
    public async Task Filtro_sem_consultorio_devolve_as_opcoes_validas()
    {
        var resposta = await ExecutarAsync("consultar_consultorios", """{"especialidade":"cardiologia","cidade":"Belo Horizonte"}""");

        Assert.Contains("especialidades_validas", resposta);
        Assert.Contains("pediatria", resposta);
        Assert.Contains("Belo Horizonte", resposta);
    }

    [Fact]
    public async Task Sem_data_oferece_as_tres_agendas_mais_proximas_e_marca_a_escolhida()
    {
        await IdentificarPorCpfAsync();
        for (var hora = 8; hora <= 11; hora++)
            _consultas.Agendas.Add(Horario(hora, 2027, 1, 4, hora));

        var resposta = await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte"}""");
        Assert.Equal(3, _consultas.UltimaBuscaLimite);
        Assert.Contains("\"agenda_id\":8", resposta);
        Assert.DoesNotContain("\"agenda_id\":11", resposta);

        Assert.Contains("\"marcada\"", await ExecutarAsync("marcar_consulta", """{"agenda_id":9}"""));
        Assert.Equal(7, _consultas.Agendas.Single(agenda => agenda.Horario.AgendaId == 9).Paciente);
    }

    [Fact]
    public async Task Marcar_horario_nao_oferecido_e_negado()
    {
        await IdentificarPorCpfAsync();
        _consultas.Agendas.Add(Horario(8, 2027, 1, 4, 8));
        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte"}""");

        Assert.Contains("não foi oferecido", await ExecutarAsync("marcar_consulta", """{"agenda_id":99}"""));
        Assert.Empty(_consultas.Marcadas);
    }

    [Fact]
    public async Task Horario_tomado_por_outro_paciente_nao_e_marcado()
    {
        await IdentificarPorCpfAsync();
        _consultas.Agendas.Add(Horario(8, 2027, 1, 4, 8));
        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte"}""");
        _consultas.Agendas[0] = _consultas.Agendas[0] with { Paciente = 99 };

        Assert.Contains("acabou de ser ocupado", await ExecutarAsync("marcar_consulta", """{"agenda_id":8}"""));
    }

    [Fact]
    public async Task Mais_opcoes_sem_data_comeca_no_dia_seguinte_ao_ultimo_horario_oferecido()
    {
        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte"}""");
        _consultas.Agendas.Add(Horario(8, 2027, 1, 4, 8));
        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte"}""");

        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte","mais_opcoes":true}""");

        Assert.Equal(new DateTime(2027, 1, 5), _consultas.UltimaBuscaInicio);
    }

    [Fact]
    public async Task Data_informada_vale_desde_a_meia_noite_e_data_invalida_e_recusada()
    {
        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte","data":"2027-01-10"}""");
        Assert.Equal(new DateTime(2027, 1, 10), _consultas.UltimaBuscaInicio);

        await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte","data":"2026-12-30"}""");
        Assert.Equal(Agora, _consultas.UltimaBuscaInicio);

        Assert.Contains("Data inválida", await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte","data":"amanhã"}"""));
    }

    [Fact]
    public async Task Consultorio_de_outra_cidade_ou_especialidade_e_recusado()
    {
        var resposta = await BuscarAsync("""{"especialidade":"pediatria","cidade":"Belo Horizonte","consultorio_id":5}""");

        Assert.Contains("\"erro\"", resposta);
    }

    private Task<string> BuscarAsync(string argumentosJson) => ExecutarAsync("buscar_horarios_livres", argumentosJson);

    private async Task IdentificarPorCpfAsync()
    {
        await ExecutarAsync("iniciar_ditado", """{"tipo":"cpf"}""");
        await FalarAsync("um dois três.", "quatro cinco seis.", "sete oito nove zero nove.");
        Assert.Contains("Maria", await ExecutarAsync("identificar_paciente", "{}"));
    }

    private static AgendaSimulada Horario(int id, int ano, int mes, int dia, int hora, int? paciente = null) =>
        new(new HorarioDeConsulta(id, new DateTime(ano, mes, dia, hora, 0, 0), $"Dr. Teste {id}", "pediatria", Centro), paciente);

    private Task<string> ExecutarAsync(string ferramenta, string argumentosJson) =>
        _operacao.Ferramentas.Single(candidata => candidata.Nome == ferramenta)
            .Executar(argumentosJson, _atendimento, CancellationToken.None);

    private async Task FalarAsync(params string[] falas)
    {
        foreach (var fala in falas)
            await _operacao.AoReceberEventoAsync(new FalaDoCliente(fala), _atendimento, CancellationToken.None);
    }

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    private sealed record AgendaSimulada(HorarioDeConsulta Horario, int? Paciente);

    private sealed class AtendimentoSimulado : IAtendimento
    {
        public List<string> Orientacoes { get; } = [];
        public List<bool> RespostaAutomatica { get; } = [];

        public string NumeroDiscado => "9001";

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

    private sealed class ConsultasSimuladas : IConsultasMedicas
    {
        private const int PacienteLogado = 7;

        public List<AgendaSimulada> Agendas { get; } = [];
        public string? CpfConsultado { get; private set; }
        public string? CarteirinhaConsultada { get; private set; }
        public int UltimaBuscaLimite { get; private set; }
        public DateTime UltimaBuscaInicio { get; private set; }
        public IEnumerable<AgendaSimulada> Marcadas => Agendas.Where(agenda => agenda.Paciente == PacienteLogado);

        public Task<Paciente?> BuscarPacientePorCpfAsync(string cpf, CancellationToken cancellationToken)
        {
            CpfConsultado = cpf;
            return Task.FromResult(cpf == "12345678909" ? new Paciente(PacienteLogado, "Maria") : null);
        }

        public Task<Paciente?> BuscarPacientePorCarteirinhaAsync(string carteirinha, CancellationToken cancellationToken)
        {
            CarteirinhaConsultada = carteirinha;
            return Task.FromResult<Paciente?>(new Paciente(PacienteLogado, "Maria"));
        }

        public Task<IReadOnlyList<HorarioDeConsulta>> ListarConsultasMarcadasAsync(
            int pacienteId, DateTime aPartirDe, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<HorarioDeConsulta>>(Agendas
                .Where(agenda => agenda.Paciente == pacienteId && agenda.Horario.DataHora >= aPartirDe)
                .Select(agenda => agenda.Horario).ToList());

        public Task<bool> CancelarAsync(int pacienteId, int agendaId, DateTime agora, CancellationToken cancellationToken)
        {
            var indice = Agendas.FindIndex(agenda => agenda.Horario.AgendaId == agendaId && agenda.Paciente == pacienteId);
            if (indice >= 0)
                Agendas[indice] = Agendas[indice] with { Paciente = null };
            return Task.FromResult(indice >= 0);
        }

        public Task<bool> MarcarAsync(int pacienteId, int agendaId, DateTime agora, CancellationToken cancellationToken)
        {
            var indice = Agendas.FindIndex(agenda => agenda.Horario.AgendaId == agendaId && agenda.Paciente is null);
            if (indice >= 0)
                Agendas[indice] = Agendas[indice] with { Paciente = pacienteId };
            return Task.FromResult(indice >= 0);
        }

        public Task<IReadOnlyList<string>> ListarEspecialidadesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(["pediatria"]);

        public Task<IReadOnlyList<string>> ListarCidadesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(["Belo Horizonte"]);

        public Task<IReadOnlyList<Consultorio>> ListarConsultoriosAsync(
            string especialidade, string cidade, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Consultorio>>(
                especialidade == "pediatria" && cidade == "Belo Horizonte" ? [Centro] : []);

        public Task<IReadOnlyList<HorarioDeConsulta>> BuscarHorariosLivresAsync(
            string especialidade, string cidade, int? consultorioId, DateTime aPartirDe, int limite,
            CancellationToken cancellationToken)
        {
            UltimaBuscaLimite = limite;
            UltimaBuscaInicio = aPartirDe;
            return Task.FromResult<IReadOnlyList<HorarioDeConsulta>>(Agendas
                .Where(agenda => agenda.Paciente is null && agenda.Horario.DataHora >= aPartirDe)
                .OrderBy(agenda => agenda.Horario.DataHora).Take(limite)
                .Select(agenda => agenda.Horario).ToList());
        }
    }
}
