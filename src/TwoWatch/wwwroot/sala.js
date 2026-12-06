// Sincronización con el reproductor de YouTube mediante SignalR.
//
// Cómo distinguimos "un clic tuyo" de "un comando remoto que acabamos de aplicar":
// al aplicar un comando remoto anotamos qué evento del reproductor esperamos (play/pause)
// y lo ignoramos UNA vez. Todo lo demás se considera una acción del usuario y se envía.
let connection, player, dotnet, timer;
let expected = null, expectedUntil = 0;   // evento programático pendiente de ignorar
let quietUntil = 0;                       // el detector de saltos calla tras aplicar algo remoto
let desired = null; // estado que pide la sala; se borra cuando el usuario actúa
let currentRev = -1, pauseAfterLoad = false, mutedByUs = false, lastT = 0;

const now = () => Date.now();

// Corazones pixel art que aparecen flotando; solo decoración, sin texto.
const HEART = ['01100110','11111111','11111111','11111111','01111110','00111100','00011000'];
const HEART_COLORS = ['#e8557f', '#f7a8c4', '#c93a6a', '#ffd1e1'];
function heartSvg(color) {
  const rects = HEART.flatMap((row, y) => [...row].map((c, x) =>
    c === '1' ? `<rect x="${x}" y="${y}" width="1" height="1"/>` : '')).join('');
  return `<svg viewBox="0 0 8 7" shape-rendering="crispEdges" fill="${color}" aria-hidden="true">${rects}</svg>`;
}
function pixelHearts() {
  const layer = document.createElement('div');
  layer.className = 'mm-pixelhearts';
  layer.setAttribute('aria-hidden', 'true');
  for (let i = 0; i < 14; i++) {
    const h = document.createElement('span');
    h.className = 'mm-pixelheart';
    h.innerHTML = heartSvg(HEART_COLORS[i % HEART_COLORS.length]);
    h.style.left = (5 + Math.random() * 90) + '%';
    h.style.setProperty('--s', (20 + Math.floor(Math.random() * 3) * 14) + 'px');
    h.style.setProperty('--dx', (Math.random() * 60 - 30) + 'px');
    h.style.animationDelay = (Math.random() * 0.7) + 's';
    layer.appendChild(h);
  }
  (document.fullscreenElement ?? document.body).appendChild(layer);
  setTimeout(() => layer.remove(), 3200);
}

const S = { UNSTARTED: -1, ENDED: 0, PLAYING: 1, PAUSED: 2, BUFFERING: 3, CUED: 5 };

function expect(kind, ms = 4000) { expected = kind; expectedUntil = now() + ms; }
function quiet(ms = 1500) { quietUntil = now() + ms; }

function loadYT() {
  if (window.YT?.Player) return Promise.resolve();
  return new Promise(res => {
    const prev = window.onYouTubeIframeAPIReady;
    window.onYouTubeIframeAPIReady = () => { prev?.(); res(); };
    const s = document.createElement('script');
    s.src = 'https://www.youtube.com/iframe_api';
    document.head.appendChild(s);
  });
}

function send(isPlaying, t) {
  desired = null;
  if (connection?.state === 'Connected') connection.invoke('SetPlayback', isPlaying, t).catch(() => {});
}

// Si el navegador bloquea el play automático, reintenta en silencio (siempre permitido).
function ensurePlaying() {
  setTimeout(() => {
    const st = player.getPlayerState();
    if (st !== S.PLAYING && st !== S.BUFFERING && expected !== 'pause') {
      mutedByUs = true; expect('play'); player.mute(); player.playVideo();
      dotnet.invokeMethodAsync('OnNeedsTap', true);
    }
  }, 1800);
}

function applyPlayback(isPlaying, pos) {
  if (!player?.seekTo) return;
  const st = player.getPlayerState();
  quiet();
  if (Math.abs(player.getCurrentTime() - pos) > 1) {
    player.seekTo(pos, true);
    lastT = pos;
    if (expected === null) expect(isPlaying ? 'play' : 'pause', 1500);
  }
  desired = isPlaying;
  if (isPlaying) {
    if (st !== S.PLAYING) { expect('play'); player.playVideo(); ensurePlaying(); }
  } else if (st === S.PLAYING || st === S.BUFFERING) {
    expect('pause'); player.pauseVideo();
    // Si el seek deja el reproductor "cargando", pausar puede perderse: reintenta.
    desired = false;
    setTimeout(() => { if (desired === false && player.getPlayerState() !== S.PAUSED) player.pauseVideo(); }, 1200);
  }
}

function applySnapshot(s, force = false) {
  const id = s.queue[s.index] ?? null;
  if (!player?.loadVideoById) return;
  if (!id) {
    // Lista vaciada: detiene el reproductor para que no siga sonando el vídeo anterior.
    if (s.rev !== currentRev) { currentRev = s.rev; quiet(2500); expected = null; try { player.stopVideo(); } catch {} }
    return;
  }
  // Solo se recarga al cambiar de vídeo (rev). Cambios de presencia no tocan el reproductor.
  if (!force && s.rev === currentRev) return;
  currentRev = s.rev;
  quiet(2500);
  pauseAfterLoad = !s.isPlaying;
  expect('play', 8000);
  player.loadVideoById({ videoId: id, startSeconds: s.position });
  lastT = s.position;
  if (s.isPlaying) ensurePlaying();
}

function onStateChange(e) {
  const st = e.data;
  if (st !== S.PLAYING && st !== S.PAUSED) return; // buffering, cued, etc. no cuentan
  const kind = st === S.PLAYING ? 'play' : 'pause';

  if (expected && now() < expectedUntil) {
    const mine = expected === kind;
    expected = null;
    if (mine) {
      // Era el evento de un comando remoto. Si venía de una carga en pausa, pausamos ahora.
      if (kind === 'play' && pauseAfterLoad) { pauseAfterLoad = false; expect('pause'); player.pauseVideo(); }
      return;
    }
    // Otro evento distinto al esperado: el usuario actuó mientras tanto. Se envía.
  }
  expected = null;
  if (kind === 'play') pauseAfterLoad = false;
  send(kind === 'play', player.getCurrentTime());
}

let frameObserver;

export async function start(ref, hostId) {
  dotnet = ref;
  await loadYT();

  const host = document.getElementById(hostId);
  const mount = document.createElement('div');
  host.appendChild(mount);
  player = await new Promise(res => {
    const p = new YT.Player(mount, {
      host: 'https://www.youtube-nocookie.com',
      width: '100%', height: '100%',
      playerVars: { playsinline: 1, rel: 0, origin: location.origin },
      events: { onReady: () => res(p), onStateChange },
    });
  });

  // La lista de vídeos nunca crece más que el marco del reproductor.
  const frame = host.closest('.mm-frame');
  if (frame) {
    frameObserver = new ResizeObserver(() => document.documentElement.style.setProperty('--mm-frame-h', frame.offsetHeight + 'px'));
    frameObserver.observe(frame);
  }

  // Detecta saltos del usuario en la barra de progreso y vigila el aviso de sonido.
  timer = setInterval(() => {
    const t = player.getCurrentTime?.() ?? 0, st = player.getPlayerState?.();
    if (now() > quietUntil && Math.abs(t - lastT) > 2 && (st === S.PLAYING || st === S.PAUSED)) send(st === S.PLAYING, t);
    lastT = t;
    if (mutedByUs && !player.isMuted?.()) { mutedByUs = false; dotnet.invokeMethodAsync('OnNeedsTap', false); }
  }, 500);

  connection = new signalR.HubConnectionBuilder()
    .withUrl('/hubs/sala')
    .withAutomaticReconnect()
    .build();

  connection.on('State', s => { dotnet.invokeMethodAsync('OnState', s); applySnapshot(s); });
  connection.on('Playback', applyPlayback);
  connection.on('NoteAdded', n => dotnet.invokeMethodAsync('OnNote', n));
  connection.on('Heart', () => pixelHearts());
  connection.onreconnected(async () => {
    const s = await connection.invoke('GetState');
    dotnet.invokeMethodAsync('OnState', s);
    applySnapshot(s, true);
  });

  await connection.start();
  const s = await connection.invoke('GetState');
  dotnet.invokeMethodAsync('OnState', s);
  applySnapshot(s);
}

export function invoke(method, ...args) {
  return connection.invoke(method, ...args);
}

export async function stop() {
  frameObserver?.disconnect();
  clearInterval(timer);
  try { await connection?.stop(); } catch {}
  try { player?.destroy(); } catch {}
}
