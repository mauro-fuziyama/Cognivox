# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Projeto

Cognivox é um sistema que conecta um sistema de telefonia Asterisk a um LLM.

Stack: C#, .NET 10, MySQL e Docker.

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
- MySQL ainda não é usado no código.

A fonte das decisões de arquitetura é `docs/arquitetura.md`.

## Arquitetura

O projeto adota Arquitetura Hexagonal (Ports and Adapters).

## Regras de código

Definidas em `docs/arquitetura.md`, além de SOLID e Clean Code:

- Métodos com no máximo 50 linhas. Acima disso, divida em métodos menores com nomes significativos.
- No máximo 3 níveis de indentação dentro de um método. Extraia o bloco excedente para um método com nome sugestivo.
- Nomes de variáveis, objetos e classes devem ser descritivos. Não use nomes genéricos como `x`, `y` ou `contador`.
