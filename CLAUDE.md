# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Projeto

Cognivox é um sistema que conecta um sistema de telefonia Asterisk a um LLM.

Stack: C#, .NET 10, MySQL e Docker.

## Regra 

Não deverá ser feito nem uma suposição ou adivinhação. Caso uma informação falte ou algo seja ambiguo a dúvida deverá ser questionada e resolvida pelo usuário. A documentação deve ser atualizada.

## Segurança

Informações de senha e token nunca devem ficar expostas no código. Devem ser armazenados no arquivo de configuração appsettings.json.

## Comandos

- Compilar: `dotnet build Cognivox.slnx`
- Todos os testes: `dotnet test Cognivox.slnx`
- Um único teste: `dotnet test Cognivox.slnx --filter "FullyQualifiedName~NomeDoTeste"`
- Executar: `dotnet run --project src/presentation` ou `docker compose up --build`

`appsettings.json` contém credenciais e está no `.gitignore`. Ao criar uma configuração nova, inclua-a sem valor secreto em `src/presentation/appsettings.example.json`.

## Integrações

- Controle de chamada: AMI. Mídia: AudioSocket. LLM: OpenAI Realtime API (formato GA, não o beta).
- O áudio interno é G.711 μ-law 8 kHz em quadros de 20 ms. O AudioSocket só transporta PCM linear, e o adapter faz a conversão.
- A variável de canal `COGNIVOX_UUID` liga a sessão de áudio ao Uniqueid e ao Linkedid pelo evento VarSet. Exemplo de dialplan em `docs/asterisk/extensions.conf.example`.
- As regras de cada tipo de atendimento ficam em implementações de `IOperacao`, uma instância por chamada. O número discado (`Exten` do evento Newchannel) escolhe a operação por `Operacoes:PorNumeroDiscado`; sem correspondência, vale `OperacaoPadrao`. Cada operação e as classes que só ela usa ficam em um subdiretório de `src/application/operacoes` com o nome da função do agente (`padrao`, `transportadora`, `consulta`), com namespace correspondente (`Cognivox.Application.Operacoes.Transportadora`). O que é comum a todas fica em `operacoes/uteis` (namespace `Cognivox.Application.Operacoes.Uteis`); na raiz de `operacoes` ficam só `OperacaoFactory` e `OperacaoDispatcher`. Novas operações são registradas no `Program.cs`.
- `OperacaoDispatcher` entrega os eventos à `IOperacao` em ordem, um por vez e fora do fluxo de áudio. A operação age por `IAtendimento` e autoriza toda ação do modelo antes da execução; uma falha ao decidir nega a ação. `AtendimentoEncerrado` é entregue por último, depois que a chamada acabou, com limite de 10 segundos.
- `IOperacao.Ferramentas` declara ações próprias da operação para o modelo. Passam pela mesma autorização e fila das demais. A RAG será uma dessas ferramentas; ainda não existe no código.
- A transcrição da fala do cliente usa `gpt-transcribe`. O `gpt-live-transcribe` não aceita detecção de fala do servidor. A transcrição recebe o `prompt` de `Operacoes:<nome>:TranscriptionPrompt` (`IOperacao.PromptDeTranscricao`) ou, sem ele, de `OpenAiRealtime:TranscriptionPrompt` (contexto da ligação e orientação para ditar dígitos). A voz segue a mesma regra (`IOperacao.Voz`, `Operacoes:<nome>:Voice`, depois `OpenAiRealtime:Voice`). A `OperacaoConsulta` é a Mara (voz `shimmer`) e a `OperacaoTransportadora` é a Ana, porque ela já perdeu dígito de CPF.
- Números ditados pelo cliente, como o CPF, são montados no serviço a partir de `FalaDoCliente` (`MontadorDeDigitos`, por `TipoDeNumero`: CPF de 11 dígitos ou carteirinha de 16; a coleta fica em `ColetaDeNumero`, em `operacoes/uteis`), nunca pelo modelo de voz, que erra ao juntar pedaços. Durante o ditado a resposta automática do modelo (`create_response`) fica desligada (`IAtendimento.ResponderAutomaticamenteAsync`, desligada pela ferramenta `iniciar_ditado_do_cpf` e ligada de volta com o CPF completo); o silêncio do cliente além de `Operacoes:Transportadora:EsperaPeloCliente` faz o serviço mandar o modelo perguntar se ele continua na linha (`DitadoDeDigitos`; na `OperacaoConsulta`, `Operacoes:Consulta:EsperaPeloCliente` e a ferramenta `iniciar_ditado`). Pelo mesmo motivo, a cidade pedida pelo modelo é conferida na transcrição (`CidadeOuvida`).
- MySQL: a `OperacaoTransportadora` consulta o banco `banco_transportadora` pela porta `ITransportadoraConsultas`, implementada em `src/adapters/mysql` com MySqlConnector. Consultas sempre parametrizadas e com limite de tempo.
- MySQL (consulta médica): a `OperacaoConsulta` usa o banco `consulta_demo` (`ConnectionStrings:banco_consulta`) pela porta `IConsultasMedicas`, implementada em `src/adapters/mysql`. Identifica o paciente por CPF ou carteirinha, consulta, cancela (libera o horário: `paciente_id = NULL`) e marca consultas. Marcar e cancelar são `UPDATE` condicionais. O horário é o de Brasília (UTC-3 fixo). O número discado 9001 aciona a operação `Consulta`.

A fonte das decisões de arquitetura é `docs/arquitetura.md`.

## Arquitetura

O projeto adota Arquitetura Hexagonal (Ports and Adapters).

## Regras de código

Definidas em `docs/arquitetura.md`, além de SOLID e Clean Code:

- Métodos com no máximo 50 linhas. Acima disso, divida em métodos menores com nomes significativos.
- No máximo 3 níveis de indentação dentro de um método. Extraia o bloco excedente para um método com nome sugestivo.
- Nomes de variáveis, objetos e classes devem ser descritivos. Não use nomes genéricos como `x`, `y` ou `contador`.
