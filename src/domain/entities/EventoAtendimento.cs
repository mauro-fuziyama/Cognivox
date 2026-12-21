using Cognivox.Domain.Enums;

namespace Cognivox.Domain.Entities;

/// <summary>Acontecimento da conversa entregue à operação. Não depende do formato da OpenAI.</summary>
public abstract record EventoAtendimento;

/// <summary>Primeiro evento. A saudação do modelo não espera por ele.</summary>
public sealed record AtendimentoIniciado : EventoAtendimento;

/// <summary>
/// Último evento: o áudio deixou de passar pelo serviço, por desligamento ou transferência.
/// As ações do IAtendimento já não funcionam, e há um tempo limite para concluir.
/// </summary>
public sealed record AtendimentoEncerrado : EventoAtendimento;

/// <summary>
/// Transcrição do que o cliente falou. Vem de um modelo separado: pode divergir do que o modelo
/// de voz entendeu e chegar depois da resposta dele.
/// </summary>
public sealed record FalaDoCliente(string Texto) : EventoAtendimento;

/// <summary>Texto gerado pelo modelo. Se o cliente interrompeu, inclui trechos que ele não ouviu.</summary>
public sealed record FalaDoModelo(string Texto) : EventoAtendimento;

public sealed record ClienteComecouAFalar : EventoAtendimento;

public sealed record RespostaEncerrada(SituacaoResposta Situacao) : EventoAtendimento;

public sealed record ErroDoModelo(string Mensagem) : EventoAtendimento;
