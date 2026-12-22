using System.Text.Encodings.Web;
using System.Text.Json;
using Cognivox.Domain.Entities;

namespace Cognivox.Application.Operacoes.Consulta;

/// <summary>Formato em que a operação entrega consultas e horários ao modelo.</summary>
public static class DescricaoDaAgenda
{
    private static readonly string[] DiasDaSemana =
        ["domingo", "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado"];

    // Os acentos vão sem escape: o texto fica menor e mais claro para o modelo.
    private static readonly JsonSerializerOptions FormatoDaResposta =
        new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string DiaDaSemana(DateTime data) => DiasDaSemana[(int)data.DayOfWeek];

    public static object Descrever(HorarioDeConsulta horario) => new
    {
        agenda_id = horario.AgendaId,
        data = horario.DataHora.ToString("dd/MM/yyyy"),
        dia_da_semana = DiaDaSemana(horario.DataHora),
        hora = horario.DataHora.ToString("HH:mm"),
        medico = horario.Medico,
        especialidade = horario.Especialidade,
        consultorio = Descrever(horario.Consultorio)
    };

    public static object Descrever(Consultorio consultorio) => new
    {
        id = consultorio.Id,
        nome = consultorio.Nome,
        endereco = consultorio.Endereco,
        bairro = consultorio.Bairro,
        cidade = consultorio.Cidade,
        uf = consultorio.Uf
    };

    public static string Responder(object resposta) => JsonSerializer.Serialize(resposta, FormatoDaResposta);

    public static string EsquemaDeObjeto(
        Dictionary<string, object> propriedades, params string[] obrigatorias) => JsonSerializer.Serialize(new
        {
            type = "object",
            properties = propriedades,
            required = obrigatorias,
            additionalProperties = false
        });

    public static object Texto(string descricao) => new { type = "string", description = descricao };

    public static object Inteiro(string descricao) => new { type = "integer", description = descricao };
}
