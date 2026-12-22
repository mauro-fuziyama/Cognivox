namespace Cognivox.Domain.Entities;

public sealed record Paciente(int Id, string Nome);

public sealed record Consultorio(int Id, string Nome, string? Endereco, string? Bairro, string? Cidade, string? Uf);

/// <summary>Uma agenda de um médico. Serve tanto para a consulta marcada quanto para o horário livre.</summary>
public sealed record HorarioDeConsulta(
    int AgendaId, DateTime DataHora, string Medico, string Especialidade, Consultorio Consultorio);
