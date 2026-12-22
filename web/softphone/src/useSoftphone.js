import { useEffect, useRef, useState } from 'react';
import JsSIP from 'jssip';

// Registro SIP e uma chamada por vez, pelo WebSocket servido junto com a página.
export function useSoftphone() {
  const [conexao, setConexao] = useState('desconectado');
  const [chamada, setChamada] = useState('livre');
  const [aviso, setAviso] = useState('');
  const [mudo, setMudo] = useState(false);
  const agenteRef = useRef(null);
  const sessaoRef = useRef(null);
  const audioRef = useRef(null);

  useEffect(() => () => agenteRef.current?.stop(), []);

  function conectar(usuario, senha) {
    const agente = new JsSIP.UA({
      sockets: [new JsSIP.WebSocketInterface(`wss://${window.location.host}/ws`)],
      uri: `sip:${usuario}@${window.location.hostname}`,
      password: senha,
    });
    agente.on('registered', () => { setConexao('conectado'); setAviso(''); });
    agente.on('registrationFailed', (evento) => falharRegistro(evento.cause));
    agente.on('disconnected', () => setConexao('desconectado'));
    agenteRef.current = agente;
    setConexao('conectando');
    agente.start();
  }

  function falharRegistro(causa) {
    setAviso(`Falha no registro: ${causa}`);
    desconectar();
  }

  function desconectar() {
    agenteRef.current?.stop();
    agenteRef.current = null;
    setConexao('desconectado');
  }

  function tocarAudioRemoto({ peerconnection }) {
    peerconnection.addEventListener('track', (evento) => {
      audioRef.current.srcObject = evento.streams[0];
    });
  }

  function encerrada(motivo) {
    sessaoRef.current = null;
    setChamada('livre');
    setMudo(false);
    setAviso(motivo);
  }

  function ligar(numero) {
    setAviso('');
    setChamada('chamando');
    sessaoRef.current = agenteRef.current.call(`sip:${numero}@${window.location.hostname}`, {
      mediaConstraints: { audio: true, video: false },
      eventHandlers: {
        peerconnection: tocarAudioRemoto,
        confirmed: () => setChamada('em ligação'),
        ended: () => encerrada('Chamada encerrada'),
        failed: (evento) => encerrada(`Chamada não completada: ${evento.cause}`),
      },
    });
  }

  function desligar() {
    sessaoRef.current?.terminate();
  }

  function alternarMudo() {
    const sessao = sessaoRef.current;
    if (!sessao) return;
    if (mudo) sessao.unmute({ audio: true });
    else sessao.mute({ audio: true });
    setMudo(!mudo);
  }

  return { conexao, chamada, aviso, mudo, audioRef, conectar, desconectar, ligar, desligar, alternarMudo };
}
