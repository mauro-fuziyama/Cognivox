# Cognivox

Serviço em .NET 10 que liga chamadas do Asterisk à OpenAI Realtime API para atendimento por voz.

- **Controle de chamada:** AMI
- **Áudio:** AudioSocket, em quadros de 20 ms
- **Regras de atendimento:** implementações de `IOperacao`, escolhidas pelo número discado

O modelo pode transferir a chamada para uma fila, encerrar e enviar DTMF. Quando o cliente fala por cima, a resposta é interrompida.

> Estado atual: a primeira chamada real funcionou em 21/12/2026, com Asterisk 24.0.0. Os testes automatizados usam Asterisk e OpenAI simulados. O MySQL é usado só pela `OperacaoTeste`.

> Transferência: enquanto `Ami:Queues` estiver vazio, as operações `Padrao` e `Teste` só avisam o cliente de que a ligação está sendo transferida. Nenhuma transferência é feita, e a chamada continua.

## Requisitos

- SDK do .NET 10
- Asterisk com `app_audiosocket`, `func_uuid` e AMI ativos
- Chave de API da OpenAI
- MySQL com o banco da transportadora, usado pela `OperacaoTeste`

## Configuração

1. Copie `src/presentation/appsettings.example.json` para `src/presentation/appsettings.json`. Esse arquivo guarda credenciais e não é versionado.
2. Preencha as seções:

| Seção | Conteúdo |
| --- | --- |
| `ConnectionStrings:banco_transportadora` | Conexão com o banco da transportadora. O serviço não inicia sem ela |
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

Em container, com `Ami:Host` apontando para o IP do Asterisk e a conexão do MySQL sem usar `localhost`, que ali é o próprio container:

```
docker compose up --build
```

## Problemas conhecidos

**O Asterisk registra `AudioSocket connection ... timedout after MAX_CONNECT_TIMEOUT_MSEC (2000)`.** O serviço está no ar, mas um firewall no caminho bloqueia ou atrasa a conexão. Além do firewall do Windows, verifique o do antivírus: o Norton 360 causou esse erro ao reter a primeira conexão após cada início do serviço. Libere a entrada na porta TCP 9092 só para o IP do Asterisk.

## Testes

```
dotnet test Cognivox.slnx
```

## Operação de teste

A `OperacaoTeste`, de nome `Teste`, atende como uma transportadora. Para usá-la, associe um número discado a `Teste` em `Operacoes:PorNumeroDiscado`.

| Ferramenta | Entrada | Resultado |
| --- | --- | --- |
| `consultar_pedidos` | CPF | Pedidos do cliente, do status mais recente ao mais antigo, com a filial em que cada um está |
| `listar_cidades_com_filial` | UF | Cidades do estado com filial |
| `consultar_filiais` | Cidade | Endereço e horário de abertura e fechamento |

- O CPF é a única identificação do cliente.
- As filiais funcionam de segunda a sexta-feira. Esse dado não está no banco: fica nas instruções da operação.
- As consultas são só de leitura, com limite de 5 segundos para conectar e 5 para executar.
- Os dados de teste, fictícios, estão em [dados_teste_transportadora.sql](docs/dados_teste_transportadora.sql). O script não cria as tabelas nem os registros de `status_pedido`.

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
| `src/adapters` | AMI, AudioSocket, Realtime API e MySQL |
| `src/presentation` | Host e configuração |
| `tests` | Testes automatizados |
