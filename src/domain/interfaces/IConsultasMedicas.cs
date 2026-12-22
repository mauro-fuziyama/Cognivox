using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

/// <summary>Porta do banco de consultas médicas: pacientes, consultórios e agenda.</summary>
public interface IConsultasMedicas
{
    /// <param name="cpf">Somente os 11 dígitos.</param>
    Task<Paciente?> BuscarPacientePorCpfAsync(string cpf, CancellationToken cancellationToken);

    /// <param name="carteirinha">Somente os 16 dígitos.</param>
    Task<Paciente?> BuscarPacientePorCarteirinhaAsync(string carteirinha, CancellationToken cancellationToken);

    /// <returns>Consultas do paciente a partir do instante informado, da mais próxima à mais distante.</returns>
    Task<IReadOnlyList<HorarioDeConsulta>> ListarConsultasMarcadasAsync(
        int pacienteId, DateTime aPartirDe, CancellationToken cancellationToken);

    /// <summary>Libera o horário. Só cancela consulta do próprio paciente, que ainda não aconteceu.</summary>
    /// <returns>False quando não havia consulta para cancelar.</returns>
    Task<bool> CancelarAsync(int pacienteId, int agendaId, DateTime agora, CancellationToken cancellationToken);

    /// <summary>Marca só se o horário ainda estiver livre e no futuro.</summary>
    /// <returns>False quando o horário já foi tomado ou passou.</returns>
    Task<bool> MarcarAsync(int pacienteId, int agendaId, DateTime agora, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ListarEspecialidadesAsync(CancellationToken cancellationToken);

    /// <summary>Cidades que têm consultório.</summary>
    Task<IReadOnlyList<string>> ListarCidadesAsync(CancellationToken cancellationToken);

    /// <summary>Consultórios da cidade com médico da especialidade.</summary>
    Task<IReadOnlyList<Consultorio>> ListarConsultoriosAsync(
        string especialidade, string cidade, CancellationToken cancellationToken);

    /// <param name="consultorioId">Null para qualquer consultório da cidade.</param>
    /// <returns>Os primeiros horários livres a partir do instante informado, em ordem de data.</returns>
    Task<IReadOnlyList<HorarioDeConsulta>> BuscarHorariosLivresAsync(
        string especialidade, string cidade, int? consultorioId, DateTime aPartirDe, int limite,
        CancellationToken cancellationToken);
}
