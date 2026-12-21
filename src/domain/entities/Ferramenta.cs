using Cognivox.Domain.Interfaces;

namespace Cognivox.Domain.Entities;

/// <param name="argumentosJson">Argumentos escolhidos pelo modelo, conforme o esquema da ferramenta.</param>
/// <returns>Texto devolvido ao modelo, que o usa para responder ao cliente.</returns>
public delegate Task<string> ExecucaoFerramenta(
    string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken);

/// <summary>
/// Ação própria de uma operação, oferecida ao modelo, como uma busca em base de conhecimento.
/// O modelo só vê o nome, a descrição e o esquema; quem executa é a operação.
/// </summary>
/// <param name="Descricao">Diz ao modelo o que a ferramenta faz e quando usar.</param>
/// <param name="ParametrosJson">JSON Schema dos argumentos.</param>
public sealed record Ferramenta(string Nome, string Descricao, string ParametrosJson, ExecucaoFerramenta Executar);
