using Cognivox.Application.Operacoes;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Presentation;

public static class OperacaoServiceCollectionExtensions
{
    /// <summary>Registra uma operação, instanciada a cada chamada com suas dependências injetadas.</summary>
    public static IServiceCollection AddOperacao<TOperacao>(this IServiceCollection services, string nome)
        where TOperacao : class, IOperacao =>
        services.AddSingleton(provider =>
            new OperacaoRegistrada(nome, () => ActivatorUtilities.CreateInstance<TOperacao>(provider)));
}
