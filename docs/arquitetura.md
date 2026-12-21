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

# Operações de atendimento
* As regras de cada tipo de atendimento são implementações de IOperacao, com uma instância por chamada
* A operação é escolhida pelo número discado (Exten do evento Newchannel do AMI)
* A operação recebe os eventos da conversa em tipos próprios do domínio, fora do fluxo de áudio
* A operação é avisada do início e do fim da chamada
* A operação autoriza cada ação pedida pelo modelo antes da execução
* A operação pode oferecer ferramentas próprias ao modelo, como a busca em uma RAG, que será definida depois
* As filas de transferência ainda não serão configuradas. Por enquanto, o cliente apenas ouve que a ligação está sendo transferida
* A OperacaoTeste informa pedidos, identificando o cliente pelo CPF, e filiais, a partir do banco MySQL da transportadora
* As customizações de cada atendimento, como consultas a recursos externos incluídas no contexto da conversa, são implementadas na própria operação
