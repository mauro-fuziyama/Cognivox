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
- As regras de cada tipo de atendimento ficam em implementações de `IOperacao`, uma instância por chamada. O número discado (`Exten` do evento Newchannel) escolhe a operação por `Operacoes:PorNumeroDiscado`; sem correspondência, vale `OperacaoPadrao`. Novas operações vão em `src/application/operacoes` e são registradas no `Program.cs`.
- `OperacaoDispatcher` entrega os eventos à `IOperacao` em ordem, um por vez e fora do fluxo de áudio. A operação age por `IAtendimento` e autoriza toda ação do modelo antes da execução; uma falha ao decidir nega a ação. `AtendimentoEncerrado` é entregue por último, depois que a chamada acabou, com limite de 10 segundos.
- `IOperacao.Ferramentas` declara ações próprias da operação para o modelo. Passam pela mesma autorização e fila das demais. A RAG será uma dessas ferramentas; ainda não existe no código.
- A transcrição da fala do cliente usa `gpt-transcribe`. O `gpt-live-transcribe` não aceita detecção de fala do servidor.
- MySQL: a `OperacaoTeste` consulta o banco `banco_transportadora` pela porta `ITransportadoraConsultas`, implementada em `src/adapters/mysql` com MySqlConnector. Consultas sempre parametrizadas e com limite de tempo.

A fonte das decisões de arquitetura é `docs/arquitetura.md`.

## Arquitetura

O projeto adota Arquitetura Hexagonal (Ports and Adapters).

## Regras de código

Definidas em `docs/arquitetura.md`, além de SOLID e Clean Code:

- Métodos com no máximo 50 linhas. Acima disso, divida em métodos menores com nomes significativos.
- No máximo 3 níveis de indentação dentro de um método. Extraia o bloco excedente para um método com nome sugestivo.
- Nomes de variáveis, objetos e classes devem ser descritivos. Não use nomes genéricos como `x`, `y` ou `contador`.
