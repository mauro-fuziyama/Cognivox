namespace Cognivox.Domain.Interfaces;

public interface IOperacaoFactory
{
    /// <summary>Cria a operação associada ao número discado ou, se não houver, a operação padrão.</summary>
    IOperacao Criar(string numeroDiscado);
}
