import { useState } from 'react';
import { useSoftphone } from './useSoftphone.js';

// Os mesmos números do dialplan em deploy/asterisk/etc/extensions.conf.
const ATENDIMENTOS = [
  { numero: '9000', nome: 'Atendimento padrão' },
  { numero: '9001', nome: 'Consultas médicas' },
];

function FormularioDeAcesso({ conexao, aoConectar }) {
  const [usuario, setUsuario] = useState('');
  const [senha, setSenha] = useState('');

  function enviar(evento) {
    evento.preventDefault();
    aoConectar(usuario.trim(), senha);
  }

  return (
    <form onSubmit={enviar}>
      <label>Ramal
        <input value={usuario} onChange={(evento) => setUsuario(evento.target.value)} required />
      </label>
      <label>Senha
        <input type="password" value={senha} onChange={(evento) => setSenha(evento.target.value)} required />
      </label>
      <button disabled={conexao === 'conectando'}>Conectar</button>
    </form>
  );
}

function Telefone({ softphone }) {
  const { chamada, mudo, ligar, desligar, alternarMudo, desconectar } = softphone;

  if (chamada === 'livre') {
    return (
      <>
        {ATENDIMENTOS.map(({ numero, nome }) => (
          <button key={numero} onClick={() => ligar(numero)}>Ligar {numero} · {nome}</button>
        ))}
        <button className="secundario" onClick={desconectar}>Desconectar</button>
      </>
    );
  }
  return (
    <>
      <button className="secundario" onClick={alternarMudo}>{mudo ? 'Ativar microfone' : 'Silenciar microfone'}</button>
      <button className="desligar" onClick={desligar}>Desligar</button>
    </>
  );
}

export default function App() {
  const softphone = useSoftphone();
  const { conexao, chamada, aviso, audioRef, conectar } = softphone;

  return (
    <main>
      <h1>Softphone de teste</h1>
      <p role="status">Ramal {conexao} · Chamada: {chamada}</p>
      {aviso && <p className="aviso">{aviso}</p>}
      {conexao === 'conectado' || chamada !== 'livre'
        ? <Telefone softphone={softphone} />
        : <FormularioDeAcesso conexao={conexao} aoConectar={conectar} />}
      <audio ref={audioRef} autoPlay />
    </main>
  );
}
