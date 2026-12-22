# Cognivox

Serviço em .NET 10 que liga chamadas do Asterisk à OpenAI Realtime API para atendimento por voz.

- **Controle de chamada:** AMI
- **Áudio:** AudioSocket, em quadros de 20 ms
- **Regras de atendimento:** implementações de `IOperacao`, escolhidas pelo número discado

O modelo pode transferir a chamada para uma fila, encerrar e enviar DTMF. Quando o cliente fala por cima, a resposta é interrompida.

> Estado atual: a primeira chamada real funcionou em 21/12/2026, com Asterisk 24.0.0. Os testes automatizados usam Asterisk e OpenAI simulados. O MySQL é usado pelas operações `Transportadora` e `Consulta`.

> Transferência: enquanto `Ami:Queues` estiver vazio, as operações `Padrao`, `Transportadora` e `Consulta` só avisam o cliente de que a ligação está sendo transferida. Nenhuma transferência é feita, e a chamada continua.

## Requisitos

- SDK do .NET 10
- Asterisk com `app_audiosocket`, `func_uuid` e AMI ativos
- Chave de API da OpenAI
- MySQL com o banco da transportadora, usado pela `OperacaoTransportadora`, e o banco de consultas médicas, usado pela `OperacaoConsulta`

## Configuração

1. Copie `src/presentation/appsettings.example.json` para `src/presentation/appsettings.json`. Esse arquivo guarda credenciais e não é versionado.
2. Preencha as seções:

| Seção | Conteúdo |
| --- | --- |
| `ConnectionStrings:banco_transportadora` | Conexão com o banco da transportadora. O serviço não inicia sem ela |
| `ConnectionStrings:banco_consulta` | Conexão com o banco de consultas médicas. O serviço não inicia sem ela |
| `Ami` | Endereço, usuário e senha do AMI. `Queues` associa o nome de cada fila à extensão no dialplan |
| `AudioSocket` | Endereço e porta em que o serviço ouve (padrão `127.0.0.1:9092`) |
| `OpenAiRealtime` | Chave, modelo e transcrição. `Voice` e `TranscriptionPrompt` são os padrões, usados quando a operação não define os seus |
| `Operacoes:PorNumeroDiscado` | Número discado e nome da operação. Sem associação, vale `Padrao` |
| `Operacoes:<nome>:Voice` e `Operacoes:<nome>:TranscriptionPrompt` | Voz e contexto da transcrição de cada operação (`Transportadora`, `Consulta`). Vazios, valem `OpenAiRealtime:Voice` e `OpenAiRealtime:TranscriptionPrompt`. A voz vale desde o início da chamada, porque a Realtime não a troca depois que o modelo fala |
| `Operacoes:Consulta:EsperaPeloCliente` | Igual a `Operacoes:Transportadora:EsperaPeloCliente`, para a operação `Consulta`, no ditado do CPF ou da carteirinha |
| `Operacoes:Transportadora:EsperaPeloCliente` | Na operação `Transportadora`, durante o ditado do CPF, quanto o atendente espera o cliente começar a falar antes de perguntar se ele continua na linha. Formato `00:00:10` (padrão); deve ser maior que zero |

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

## Implantação na VPS

Planejada e ainda não testada: Asterisk, serviço, MySQL e um softphone WebRTC de teste em containers numa VPS. O roteiro e as pendências estão em [implantacao-vps.md](docs/implantacao-vps.md).

## Problemas conhecidos

**O Asterisk registra `AudioSocket connection ... timedout after MAX_CONNECT_TIMEOUT_MSEC (2000)`.** O serviço está no ar, mas um firewall no caminho bloqueia ou atrasa a conexão. Além do firewall do Windows, verifique o do antivírus: o Norton 360 causou esse erro ao reter a primeira conexão após cada início do serviço. Libere a entrada na porta TCP 9092 só para o IP do Asterisk.

**O atendente entende algo diferente do que o cliente disse.** Para ver no console o que foi transcrito e o que o modelo enviou às ferramentas, inclua em `Logging:LogLevel`:

```json
"Cognivox.Application.VoiceConversation": "Debug"
```

Esse registro contém dados pessoais, como o CPF. Use só em teste e retire depois.

## Testes

```
dotnet test Cognivox.slnx
```

## Operação Transportadora

A `OperacaoTransportadora`, de nome `Transportadora`, atende como uma transportadora. Para usá-la, associe um número discado a `Transportadora` em `Operacoes:PorNumeroDiscado`.

| Ferramenta | Entrada | Resultado |
| --- | --- | --- |
| `iniciar_ditado_do_cpf` | Nenhuma. O atendente a chama antes de pedir o CPF, inclusive quando pede de novo | Descarta os dígitos já ouvidos e desliga a resposta automática do modelo. Ela volta quando o CPF fica completo |
| `consultar_pedidos` | Nenhuma: usa o CPF montado pelo serviço. Se a transcrição da última fala ainda não chegou, o atendente pede um momento, e o serviço retoma a conversa quando ela chegar | Pedidos do cliente, do status mais recente ao mais antigo, com a filial em que cada um está |
| `listar_cidades_com_filial` | UF | Cidades do estado com filial |
| `consultar_filiais` | Cidade | Endereço e horário de abertura e fechamento. Se a transcrição da última fala do cliente citar outra cidade com filial, sem ambiguidade, vale a da transcrição |

- Durante o ditado, o modelo não responde sozinho a cada grupo de dígitos, porque ele ouve errado e conclui o que não deve. Ele só fala quando o serviço manda: ao completar o CPF, ao reprovar os dígitos verificadores ou quando o cliente fica em silêncio por `EsperaPeloCliente`. Se o atendente não chamar `iniciar_ditado_do_cpf`, o ditado segue sem essa proteção.
- O CPF é a única identificação do cliente. O serviço o monta a partir da transcrição das falas, porque o modelo de voz erra ao juntar dígitos ditados com pausas. Se os dígitos verificadores não conferem, o atendente pede que ele seja repetido, sem consultar o banco.
- As filiais funcionam de segunda a sexta-feira. Esse dado não está no banco: fica nas instruções da operação.
- As consultas são só de leitura, com limite de 5 segundos para conectar e 5 para executar.
- Os dados de teste, fictícios, estão em [dados_teste_transportadora.sql](docs/dados_teste_transportadora.sql). O script não cria as tabelas nem os registros de `status_pedido`.

## Operação de consulta

A `OperacaoConsulta`, de nome `Consulta`, atende como uma central de consultas médicas. Para usá-la, associe um número discado a `Consulta` em `Operacoes:PorNumeroDiscado` (o exemplo usa 9001). Os dados fictícios do banco `consulta_demo` estão em [dados_teste_consulta.sql](docs/dados_teste_consulta.sql); o script não cria as tabelas nem as especialidades.

| Ferramenta | Entrada | Resultado |
| --- | --- | --- |
| `obter_data_e_hora_atual` | Nenhuma | Data, dia da semana e hora em Brasília (UTC-3 fixo), para converter "amanhã" ou "dia 15" em data |
| `iniciar_ditado` | `tipo`: `cpf` ou `carteirinha` | Descarta os dígitos já ouvidos e desliga a resposta automática do modelo até o número ficar completo |
| `identificar_paciente` | Nenhuma: usa o número que o serviço montou | Nome do paciente, ou erro se o número não existir |
| `consultar_consultas_marcadas` | Nenhuma | Consultas futuras do paciente, com dia, hora, médico e endereço |
| `cancelar_consulta` | `agenda_id` | Libera o horário (`paciente_id = NULL`). Só cancela consulta futura do próprio paciente |
| `consultar_consultorios` | Especialidade e cidade | Consultórios da cidade com médico da especialidade |
| `buscar_horarios_livres` | Especialidade, cidade, `consultorio_id`, `data` e `mais_opcoes` (os três últimos opcionais) | Os 3 primeiros horários livres. Com `data`, a partir das 00:00 do dia (ou de agora, se for hoje). Com `mais_opcoes` e sem data, a partir do dia seguinte ao último horário oferecido |
| `marcar_consulta` | `agenda_id` | Marca um dos horários oferecidos, se ainda estiver livre |

- O paciente se identifica por CPF (11 dígitos) ou carteirinha (16 dígitos). O serviço monta o número a partir da transcrição, como na operação `Transportadora`. A carteirinha só tem o tamanho conferido.
- Consultar consultas marcadas, cancelar e marcar exigem o paciente identificado. Saber os consultórios de uma especialidade não exige: a Mara não pede CPF nem carteirinha nesse caso. `marcar_consulta` só aceita um `agenda_id` devolvido pela última busca com resultado.
- Marcar e cancelar são `UPDATE` condicionais: se outro paciente tomar o horário antes, a marcação falha e o atendente busca outros.
- Se a cidade, a especialidade ou o consultório não existirem, a ferramenta devolve as especialidades e as cidades válidas. A cidade pedida pelo modelo é conferida na transcrição, como na `Transportadora`.
- A atendente da `Consulta` é a Mara, com a voz `shimmer` e um tom calmo e acolhedor, para soar como outro serviço em relação à Ana, da `Transportadora` (voz `marin`). Voz e prompt de transcrição vêm de `Operacoes:Consulta`.
- O horário de Brasília é fixo em UTC-3, sem horário de verão.

## Novo tipo de atendimento

1. Crie em `src/application/operacoes` um subdiretório com o nome da função do agente, como `transportadora`, `consulta` ou `padrao`. Nele ficam a classe que implementa `IOperacao` e as classes que só ela usa. O namespace segue o subdiretório, como `Cognivox.Application.Operacoes.Transportadora`. A classe implementa:
   - `Instrucoes` e `Filas`: orientações do modelo e filas permitidas.
   - `Ferramentas`: ações próprias que o modelo pode pedir, como uma busca em base de conhecimento. Pode ser vazia.
   - `AoReceberEventoAsync`: recebe início e fim da chamada, fala do cliente e do modelo em texto, início da fala do cliente, fim de resposta e erro.
   - `AutorizarAcaoAsync`: decide se uma ação pedida pelo modelo (transferir, encerrar, enviar DTMF ou uma ferramenta própria) pode ser executada.
2. Registre-a no `Program.cs` com `AddOperacao<MinhaOperacao>("MinhaOperacao")`.
3. Associe o número em `Operacoes:PorNumeroDiscado`.

Cada chamada recebe sua própria instância. Por `IAtendimento`, a operação pode transferir, encerrar, enviar DTMF, mudar as instruções, incluir informações no contexto, ligar ou desligar a resposta automática do modelo e fazer o modelo falar.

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
| `src/application` | Conversa, operações e tools. Cada operação fica em `operacoes/<função do agente>`, e o que é comum a todas fica em `operacoes` |
| `src/adapters` | AMI, AudioSocket, Realtime API e MySQL |
| `src/presentation` | Host e configuração |
| `tests` | Testes automatizados |
| `web/softphone` | Softphone WebRTC de teste, em React |
| `deploy` | Containers e configuração da VPS |
