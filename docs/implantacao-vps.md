# Implantação na VPS com softphone de teste

> **Situação: planejado, ainda não testado.** A aplicação está em fase de testes. Os arquivos de containers e o softphone foram escritos, mas nenhuma imagem foi construída e nada foi executado. Trate os passos abaixo como o roteiro previsto.

Ambiente: VPS com Ubuntu 24.04, IP público e sem domínio. Tudo roda em containers, definidos em [docker-compose.vps.yml](../docker-compose.vps.yml). O `docker-compose.yml` continua sendo o de execução só do serviço.

```
Navegador ──HTTPS 443──► web (Nginx: página e /ws) ──WS 127.0.0.1:8088──► asterisk
Navegador ──DTLS-SRTP, UDP 10000-10100─────────────────────────────────► asterisk
asterisk ──AMI 5038 / AudioSocket 9092──► cognivox ──► MySQL 127.0.0.1:3306 e OpenAI
```

| Container | Papel |
| --- | --- |
| `web` | Nginx com o softphone em React (`web/softphone`) e o proxy do WebSocket |
| `asterisk` | Asterisk 24.0.0 compilado na imagem (`deploy/asterisk`) |
| `cognivox` | O serviço |
| `mysql` | MySQL 8.4, com os arquivos de dados em `dados/mysql` no servidor |
| `certbot` | Emite e renova o certificado do Let's Encrypt para o IP |

## Passos

1. Instale o Docker Engine com o plugin Compose ([documentação](https://docs.docker.com/engine/install/ubuntu/)) e o `jq`: `sudo apt install jq`.
2. Copie o repositório para a VPS.
3. Crie `src/presentation/appsettings.json` a partir do exemplo e preencha:

| Chave | Valor na VPS |
| --- | --- |
| `ConnectionStrings:banco_transportadora` | `Server=127.0.0.1;Database=transportador_demo;User ID=...;Password=...` |
| `ConnectionStrings:banco_consulta` | `Server=127.0.0.1;Database=consulta_demo;User ID=...;Password=...` |
| `Ami:Host` e `AudioSocket:ListenAddress` | `127.0.0.1` |
| `Ami:Username` e `Ami:Secret` | O usuário AMI é criado no Asterisk com esses valores |
| `OpenAiRealtime:ApiKey` | Sua chave |
| `Implantacao:IpPublico` | IP público da VPS |
| `Implantacao:IpsAutorizados` | IPs de onde os testes serão feitos, por exemplo `["203.0.113.10"]` |
| `Implantacao:MySqlSenhaRoot` | Senha do `root` do MySQL |
| `Implantacao:Softphone:Usuario` e `:Senha` | Ramal e senha digitados na página |

   As senhas aceitam letras, números e `. _ @ % + = ! -`. Use senhas longas.

4. Gere os arquivos dos containers, ative o firewall e suba tudo:

```
bash deploy/preparar.sh
sudo bash deploy/firewall.sh
sudo docker compose -f docker-compose.vps.yml up -d --build
```

5. Acesse `https://IP_DA_VPS`, informe o ramal e a senha, permita o microfone e ligue para 9000 ou 9001.

A primeira construção compila o Asterisk e demora alguns minutos.

## Certificado

O certificado para IP dura cerca de 6 dias. O `certbot` o renova sozinho, e o Nginx recarrega. Por isso a porta 80 precisa ficar aberta para a internet. Até a primeira emissão, o Nginx usa um certificado provisório e o navegador mostra um aviso. Acompanhe a emissão com:

```
sudo docker compose -f docker-compose.vps.yml logs certbot
```

Ao subir o `certbot`, você aceita os termos de uso do Let's Encrypt. A conta é registrada sem e-mail.

## Firewall

`deploy/firewall.sh` mantém o SSH, abre a porta 80 a todos e libera 443 e UDP 10000-10100 só para os IPs autorizados. Se o seu IP mudar, ajuste `IpsAutorizados` e rode o script de novo. Se o provedor da VPS tiver um firewall próprio, libere nele as mesmas portas.

## Banco de dados

Os bancos, os usuários e os dados de teste são criados só na primeira subida, quando `dados/mysql` está vazia. Mudar senhas no `appsettings.json` depois disso exige alterá-las também no MySQL. O esquema está em `deploy/mysql`; o usuário da transportadora só lê, e o de consultas lê e altera.

## Problemas

- **A chamada conecta, mas não há áudio.** Confira a faixa UDP no firewall. Se o IP público não estiver na interface de rede do servidor (`ip addr`), há NAT, e o Asterisk precisa de ajuste.
- **O registro falha.** Veja `sudo docker compose -f docker-compose.vps.yml logs asterisk web`.
- **Mudou senha do ramal ou do AMI.** Rode `bash deploy/preparar.sh` e `sudo docker compose -f docker-compose.vps.yml restart asterisk cognivox`.

## Pendências antes do uso

1. Construir as imagens (`docker compose -f docker-compose.vps.yml build`) e corrigir o que falhar, inclusive os módulos do Asterisk.
2. Testar `deploy/preparar.sh` e a criação dos bancos numa pasta `dados/mysql` vazia.
3. Na VPS, conferir a emissão do certificado para o IP e as regras do firewall.
4. Confirmar o registro do ramal: o navegador usa `wss` até o Nginx, e o Asterisk recebe `ws`.
5. Fazer chamadas para 9000 e 9001 e conferir o áudio nos dois sentidos.
6. Gerar o `package-lock.json` do softphone, para fixar as versões das dependências.
