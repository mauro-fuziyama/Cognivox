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
* Cada operação e suas dependências ficam em um subdiretório de operacoes com o nome da função do agente, como operacoes/transportadora e operacoes/padrao. O que é comum a todas as operações fica em operacoes/uteis; na raiz de operacoes ficam só OperacaoFactory e OperacaoDispatcher
* A operação é escolhida pelo número discado (Exten do evento Newchannel do AMI)
* A operação recebe os eventos da conversa em tipos próprios do domínio, fora do fluxo de áudio
* A operação é avisada do início e do fim da chamada
* A operação autoriza cada ação pedida pelo modelo antes da execução
* A operação pode oferecer ferramentas próprias ao modelo, como a busca em uma RAG, que será definida depois
* As filas de transferência ainda não serão configuradas. Por enquanto, o cliente apenas ouve que a ligação está sendo transferida
* A OperacaoTransportadora informa pedidos, identificando o cliente pelo CPF, e filiais, a partir do banco MySQL da transportadora
* A OperacaoConsulta (nome Consulta) consulta, cancela e marca consultas médicas, identificando o paciente por CPF ou carteirinha, a partir do banco MySQL de consultas (porta IConsultasMedicas)
* A coleta de números ditados (CPF, carteirinha) é comum às operações e fica em operacoes/uteis (ColetaDeNumero, MontadorDeDigitos, DitadoDeDigitos)
* As customizações de cada atendimento, como consultas a recursos externos incluídas no contexto da conversa, são implementadas na própria operação

# Implantação
* Situação: planejada e documentada, ainda não testada. Detalhes em implantacao-vps.md
* VPS com Ubuntu 24.04, tudo em containers (docker-compose.vps.yml), com os dados do MySQL mapeados para o filesystem
* Testes por softphone WebRTC: página estática em React (web/softphone)
* Sem domínio: certificado Let's Encrypt para o IP público
* Acesso à página e ao áudio só a partir de IPs autorizados
