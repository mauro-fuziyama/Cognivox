using MySqlConnector;

namespace Cognivox.Adapters.MySql;

internal static class FonteDeDadosMySql
{
    // O cliente espera em silêncio na linha, então a consulta precisa desistir cedo.
    public const uint LimiteEmSegundos = 5;

    public static MySqlDataSource Criar(string connectionString)
    {
        var configuracao = new MySqlConnectionStringBuilder(connectionString)
        {
            ConnectionTimeout = LimiteEmSegundos,
            DefaultCommandTimeout = LimiteEmSegundos
        };
        return new MySqlDataSource(configuracao.ConnectionString);
    }
}
