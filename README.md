# Cognivox

Serviço em .NET 10 que liga chamadas do Asterisk à OpenAI Realtime API para atendimento por voz.

- **Controle de chamada:** AMI
- **Áudio:** AudioSocket, em quadros de 20 ms
- **Regras de atendimento:** implementações de `IOperacao`, escolhidas pelo número discado

O modelo pode transferir a chamada para uma fila, encerrar e enviar DTMF. Quando o cliente fala por cima, a resposta é interrompida.

> Estado atual: testado com Asterisk e OpenAI simulados. Falta validar com uma chamada real. O MySQL está previsto, mas ainda não é usado.

> Transferência: enquanto `Ami:Queues` estiver vazio, a `OperacaoPadrao` só avisa o cliente de que a ligação está sendo transferida. Nenhuma transferência é feita, e a chamada continua.

## Requisitos

- SDK do .NET 10
- Asterisk com `app_audiosocket`, `func_uuid` e AMI ativos
- Chave de API da OpenAI

## Configuração

1. Copie `src/presentation/appsettings.example.json` para `src/presentation/appsettings.json`. Esse arquivo guarda credenciais e não é versionado.
2. Preencha as seções:

| Seção | Conteúdo |
| --- | --- |
| `Ami` | Endereço, usuário e senha do AMI. `Queues` associa o nome de cada fila à extensão no dialplan |
| `AudioSocket` | Endereço e porta em que o serviço ouve (padrão `127.0.0.1:9092`) |
| `OpenAiRealtime` | Chave, modelo, voz e transcrição |
| `Operacoes:PorNumeroDiscado` | Número discado e nome da operação. Sem associação, vale `Padrao` |

3. No Asterisk, adapte [extensions.conf.example](docs/asterisk/extensions.conf.example). O usuário AMI precisa de `read=call,dialplan` e `write=call,originate`.

Com o Asterisk em outra máquina, `AudioSocket:ListenAddress` deve ser o IP deste computador na rede do Asterisk, e o dialplan deve apontar para esse mesmo IP. A porta precisa estar liberada no firewall.

O AudioSocket não tem senha nem criptografia. Exponha a porta só para o IP do Asterisk.

## Execução

```
dotnet run --project src/presentation
```

Em container, com `Ami:Host` apontando para o IP do Asterisk:

```
docker compose up --build
```

## Testes

```
dotnet test Cognivox.slnx
```

## Novo tipo de atendimento

1. Crie em `src/application/operacoes` uma classe que implemente `IOperacao`:
   - `Instrucoes` e `Filas`: orientações do modelo e filas permitidas.
   - `Ferramentas`: ações próprias que o modelo pode pedir, como uma busca em base de conhecimento. Pode ser vazia.
   - `AoReceberEventoAsync`: recebe início e fim da chamada, fala do cliente e do modelo em texto, início da fala do cliente, fim de resposta e erro.
   - `AutorizarAcaoAsync`: decide se uma ação pedida pelo modelo (transferir, encerrar, enviar DTMF ou uma ferramenta própria) pode ser executada.
2. Registre-a no `Program.cs` com `AddOperacao<MinhaOperacao>("MinhaOperacao")`.
3. Associe o número em `Operacoes:PorNumeroDiscado`.

Cada chamada recebe sua própria instância. Por `IAtendimento`, a operação pode transferir, encerrar, enviar DTMF, mudar as instruções, incluir informações no contexto e fazer o modelo falar.

O fim da chamada é sempre o último evento. Nele, as ações sobre a chamada já não funcionam, e a operação tem 10 segundos para concluir, por exemplo, uma gravação.

A transcrição da fala do cliente vem de um modelo separado. Ela pode divergir do que o modelo de voz entendeu e chegar depois da resposta.

### Ferramentas próprias e RAG

O modelo só conhece o nome, a descrição e os parâmetros da ferramenta. Quando ele a pede, a operação executa e devolve um texto, que o modelo usa para responder em voz.

```csharp
public IReadOnlyCollection<Ferramenta> Ferramentas =>
[
    new("buscar_informacao_empresa",
        "Busca informações da empresa: horários, preços, políticas e serviços.",
        """{"type":"object","properties":{"pergunta":{"type":"string"}},"required":["pergunta"]}""",
        BuscarAsync)
];

private async Task<string> BuscarAsync(
    string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken)
{
    var pergunta = ToolArguments.ReadText(argumentosJson, "pergunta");
    // Consulte aqui a base de conhecimento e devolva só os trechos relevantes.
}
```

- Ainda não há RAG no projeto: só o ponto de encaixe, testado com uma busca simulada.
- Não há limite de tempo para a ferramenta. Defina um na própria consulta, porque o modelo espera o resultado para responder.
- Se a ferramenta falhar, o erro vai para o log e o modelo é avisado de que a informação não está disponível.
- O nome não pode repetir `transferir_para_fila`, `encerrar_chamada` nem `enviar_dtmf`.

## Estrutura

Arquitetura Hexagonal, detalhada em [arquitetura.md](docs/arquitetura.md).

| Pasta | Papel |
| --- | --- |
| `src/domain` | Entidades e portas |
| `src/application` | Conversa, operações e tools |
| `src/adapters` | AMI, AudioSocket e Realtime API |
| `src/presentation` | Host e configuração |
| `tests` | Testes automatizados |
