SET NAMES utf8mb4;

CREATE TABLE `cliente` (
  `id` int NOT NULL AUTO_INCREMENT,
  `nome` varchar(100) NOT NULL,
  `cpf` varchar(20) DEFAULT NULL,
  `datacadastro` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE `filial` (
  `id` int NOT NULL AUTO_INCREMENT,
  `nome` varchar(100) NOT NULL,
  `Endereco` varchar(200) DEFAULT NULL,
  `Cidade` varchar(100) DEFAULT NULL,
  `UF` char(2) DEFAULT NULL,
  `HoraAbertura` time DEFAULT NULL,
  `HoraFechamento` time DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE `pedido` (
  `id` int NOT NULL AUTO_INCREMENT,
  `descricao` varchar(200) NOT NULL,
  `status_id` int DEFAULT NULL,
  `data_modificacao` datetime DEFAULT NULL,
  `data_cadastro` datetime DEFAULT NULL,
  `cliente_id` int DEFAULT NULL,
  `filial_id` int DEFAULT NULL,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE `status_pedido` (
  `id` int NOT NULL,
  `descricao` varchar(45) NOT NULL,
  `ativo` tinyint DEFAULT '1',
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT INTO status_pedido (id, descricao, ativo) VALUES
(1, 'Aguardando coleta', 1),
(2, 'Coletado', 1),
(3, 'Transporte entre filiais', 1),
(4, 'Aguardando saida para entrega', 1),
(5, 'Saiu para entrega', 1),
(6, 'Entregue', 1),
(7, 'Não conseguiu entregar - retentativa', 1),
(8, 'Aguardando retirada', 1),
(9, 'Cancelado', 1);
