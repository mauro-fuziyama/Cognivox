using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using MySqlConnector;

namespace Cognivox.Adapters.MySql;

/// <summary>Banco de consultas médicas. Marcar e cancelar são atualizações condicionais, sem corrida.</summary>
public sealed class MySqlConsultasMedicas(string connectionString) : IConsultasMedicas, IAsyncDisposable
{
    private const string SelecionarHorarios = """
        SELECT a.id AS agenda_id, a.datahora, m.nome AS medico, e.descricao AS especialidade,
               c.id AS consultorio_id, c.nome AS consultorio, c.endereco, c.bairro, c.cidade, c.uf
        FROM agenda a
        JOIN medicos m ON m.id = a.medico_id
        JOIN especialidades e ON e.id = m.especialidade_id
        JOIN consultorios c ON c.id = m.consultorio_id
        """;

    private const string SelecionarPacientePorCpf = "SELECT id, nome FROM paciente WHERE cpf = @valor";

    private const string SelecionarPacientePorCarteirinha = "SELECT id, nome FROM paciente WHERE carteirinha = @valor";

    private const string SelecionarConsultasMarcadas =
        SelecionarHorarios + " WHERE a.paciente_id = @paciente AND a.datahora >= @aPartirDe ORDER BY a.datahora";

    private const string SelecionarHorariosLivres = SelecionarHorarios + """
         WHERE a.paciente_id IS NULL AND a.datahora >= @aPartirDe
           AND e.descricao = @especialidade AND c.cidade = @cidade
           AND (@consultorio IS NULL OR c.id = @consultorio)
        ORDER BY a.datahora, m.nome
        LIMIT @limite
        """;

    private const string SelecionarConsultorios = """
        SELECT DISTINCT c.id AS consultorio_id, c.nome AS consultorio, c.endereco, c.bairro, c.cidade, c.uf
        FROM consultorios c
        JOIN medicos m ON m.consultorio_id = c.id
        JOIN especialidades e ON e.id = m.especialidade_id
        WHERE e.descricao = @especialidade AND c.cidade = @cidade
        ORDER BY c.nome
        """;

    private const string LiberarHorario = """
        UPDATE agenda SET paciente_id = NULL
        WHERE id = @agenda AND paciente_id = @paciente AND datahora >= @agora
        """;

    private const string OcuparHorario = """
        UPDATE agenda SET paciente_id = @paciente
        WHERE id = @agenda AND paciente_id IS NULL AND datahora >= @agora
        """;

    private readonly MySqlDataSource _dataSource = FonteDeDadosMySql.Criar(connectionString);

    public async Task<Paciente?> BuscarPacientePorCpfAsync(string cpf, CancellationToken cancellationToken) =>
        (await ConsultarAsync(SelecionarPacientePorCpf, [("@valor", cpf)], LerPaciente, cancellationToken))
        .FirstOrDefault();

    public async Task<Paciente?> BuscarPacientePorCarteirinhaAsync(string carteirinha, CancellationToken cancellationToken) =>
        (await ConsultarAsync(SelecionarPacientePorCarteirinha, [("@valor", carteirinha)], LerPaciente, cancellationToken))
        .FirstOrDefault();

    public Task<IReadOnlyList<HorarioDeConsulta>> ListarConsultasMarcadasAsync(
        int pacienteId, DateTime aPartirDe, CancellationToken cancellationToken) =>
        ConsultarAsync(
            SelecionarConsultasMarcadas, [("@paciente", pacienteId), ("@aPartirDe", aPartirDe)],
            LerHorario, cancellationToken);

    public async Task<bool> CancelarAsync(
        int pacienteId, int agendaId, DateTime agora, CancellationToken cancellationToken) =>
        await ExecutarAsync(
            LiberarHorario, [("@agenda", agendaId), ("@paciente", pacienteId), ("@agora", agora)], cancellationToken) == 1;

    public async Task<bool> MarcarAsync(
        int pacienteId, int agendaId, DateTime agora, CancellationToken cancellationToken) =>
        await ExecutarAsync(
            OcuparHorario, [("@agenda", agendaId), ("@paciente", pacienteId), ("@agora", agora)], cancellationToken) == 1;

    public Task<IReadOnlyList<string>> ListarEspecialidadesAsync(CancellationToken cancellationToken) =>
        ConsultarAsync(
            "SELECT descricao FROM especialidades WHERE descricao IS NOT NULL ORDER BY descricao", [],
            leitor => leitor.GetString("descricao"), cancellationToken);

    public Task<IReadOnlyList<string>> ListarCidadesAsync(CancellationToken cancellationToken) =>
        ConsultarAsync(
            "SELECT DISTINCT cidade FROM consultorios WHERE cidade IS NOT NULL ORDER BY cidade", [],
            leitor => leitor.GetString("cidade"), cancellationToken);

    public Task<IReadOnlyList<Consultorio>> ListarConsultoriosAsync(
        string especialidade, string cidade, CancellationToken cancellationToken) =>
        ConsultarAsync(
            SelecionarConsultorios, [("@especialidade", especialidade), ("@cidade", cidade)],
            LerConsultorio, cancellationToken);

    public Task<IReadOnlyList<HorarioDeConsulta>> BuscarHorariosLivresAsync(
        string especialidade, string cidade, int? consultorioId, DateTime aPartirDe, int limite,
        CancellationToken cancellationToken) =>
        ConsultarAsync(
            SelecionarHorariosLivres,
            [
                ("@especialidade", especialidade), ("@cidade", cidade), ("@consultorio", consultorioId),
                ("@aPartirDe", aPartirDe), ("@limite", limite)
            ],
            LerHorario, cancellationToken);

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();

    private async Task<IReadOnlyList<TLinha>> ConsultarAsync<TLinha>(
        string sql, (string Nome, object? Valor)[] parametros, Func<MySqlDataReader, TLinha> lerLinha,
        CancellationToken cancellationToken)
    {
        await using var conexao = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var comando = CriarComando(sql, parametros, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);

        var linhas = new List<TLinha>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add(lerLinha(leitor));

        return linhas;
    }

    private async Task<int> ExecutarAsync(
        string sql, (string Nome, object? Valor)[] parametros, CancellationToken cancellationToken)
    {
        await using var conexao = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var comando = CriarComando(sql, parametros, conexao);
        return await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    private static MySqlCommand CriarComando(
        string sql, (string Nome, object? Valor)[] parametros, MySqlConnection conexao)
    {
        var comando = new MySqlCommand(sql, conexao);
        foreach (var (nome, valor) in parametros)
            comando.Parameters.AddWithValue(nome, valor ?? DBNull.Value);
        return comando;
    }

    private static Paciente LerPaciente(MySqlDataReader leitor) =>
        new(leitor.GetInt32("id"), leitor.GetString("nome"));

    private static Consultorio LerConsultorio(MySqlDataReader leitor) => new(
        leitor.GetInt32("consultorio_id"),
        leitor.GetString("consultorio"),
        LerTexto(leitor, "endereco"),
        LerTexto(leitor, "bairro"),
        LerTexto(leitor, "cidade"),
        LerTexto(leitor, "uf"));

    private static HorarioDeConsulta LerHorario(MySqlDataReader leitor) => new(
        leitor.GetInt32("agenda_id"),
        leitor.GetDateTime("datahora"),
        leitor.GetString("medico"),
        leitor.GetString("especialidade"),
        LerConsultorio(leitor));

    private static string? LerTexto(MySqlDataReader leitor, string coluna)
    {
        var indice = leitor.GetOrdinal(coluna);
        return leitor.IsDBNull(indice) ? null : leitor.GetString(indice);
    }
}
