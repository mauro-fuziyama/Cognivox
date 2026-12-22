using Cognivox.Application.Operacoes.Padrao;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Operacoes;

/// <summary>Nome usado na configuração e a forma de instanciar a operação.</summary>
public sealed record OperacaoRegistrada(string Nome, Func<IOperacao> Instanciar);

public sealed class OperacaoFactory : IOperacaoFactory
{
    private readonly Dictionary<string, OperacaoRegistrada> _operacaoPorNome;
    private readonly IReadOnlyDictionary<string, string> _nomePorNumeroDiscado;
    private readonly ILogger<OperacaoFactory> _logger;

    public OperacaoFactory(
        IEnumerable<OperacaoRegistrada> operacoes,
        IReadOnlyDictionary<string, string> nomePorNumeroDiscado,
        ILogger<OperacaoFactory> logger)
    {
        _operacaoPorNome = operacoes.ToDictionary(operacao => operacao.Nome, StringComparer.OrdinalIgnoreCase);
        _nomePorNumeroDiscado = nomePorNumeroDiscado;
        _logger = logger;
        ValidarConfiguracao();
    }

    public IOperacao Criar(string numeroDiscado)
    {
        var nome = _nomePorNumeroDiscado.GetValueOrDefault(numeroDiscado, OperacaoPadrao.Nome);
        _logger.LogInformation("Operação selecionada: {Operacao}", nome);
        return _operacaoPorNome[nome].Instanciar();
    }

    /// <summary>Um nome errado na configuração deve impedir a partida, não derrubar uma chamada.</summary>
    private void ValidarConfiguracao()
    {
        var nomesDesconhecidos = _nomePorNumeroDiscado.Values
            .Append(OperacaoPadrao.Nome)
            .Where(nome => !_operacaoPorNome.ContainsKey(nome))
            .Distinct()
            .ToList();

        if (nomesDesconhecidos.Count > 0)
            throw new InvalidOperationException($"Operações não registradas: {string.Join(", ", nomesDesconhecidos)}");
    }
}
