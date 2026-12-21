# Cognivox
* Sistema que conectar um sistema de telefonia Asterisk a um LLM
* É um service em .Net que se conecta ao Asterisk a através de protocolo para controle e AudioSocket para o Audio.

# Stack
* C#
* .Net 10
* Banco MySQL
* Docker
* OpenAI Realtime API

# Boas práticas e arquitetura
* Arquitetura Hexagonal
* Boas práticas SOLID e Clean code
* Evitar funções/métodos com mais 50 linhas. Dividir em métodos menores com nomes significativos
* Evitar mais de 3 níveis de indentação dentro de um método. Transforme o corpo da identação em um método com nome sugestivo.
* Nome de variáveis, objetos e classes devem ser sugestivos, não use nomes genéricos com x, y ou contador.

