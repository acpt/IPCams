using System;
using System.Diagnostics;
using System.Threading;
using LibVLCSharp.Shared;

namespace IPCams {

    /// <summary>
    /// Painel de video para uma camara RTSP (LibVLCSharp / VLC 3.x).
    ///  - Uma unica instancia LibVLC partilhada por todas as camaras.
    ///  - RTSP sobre TCP + network-caching configuravel.
    ///  - Religa automaticamente (com backoff) em erro, fim de stream ou imagem congelada.
    ///  - Nunca chama o VLC de dentro de um evento do VLC (evita deadlocks).
    /// Mantem os mesmos campos publicos e o metodo init(url) usados pelo Form1.
    /// </summary>
    public partial class Janela : LibVLCSharp.WinForms.VideoView {

        // ---- campos usados pelo Form1 / Tools (nao mudar nomes) ----
        public string URL;
        public int x = 0;
        public int y = 0;
        public int w = 0;
        public int h = 0;
        public int r = 0;
        public int c = 0;
        public double s = 1;
        public bool On = true;
        public long Time = 0;
        public bool Detached = false;                          // em janela propria (fora da grelha)
        public System.Windows.Forms.Form DetachedForm = null;  // essa janela

        public LibVLC _libvlc;          // aponta para a instancia partilhada
        public MediaPlayer _mediaPlayer;

        // ---- configuracao global ----
        public static int NetworkCachingMs = 1000;  // buffer de rede (ms). 1000 = default do VLC; baixar so em LAN estavel
        public static bool HardwareDecoding = true; // desligar se houver tremura/verde com muitas camaras (GPU)
        public static bool RtspOverTcp = true;      // TCP evita imagem cinzenta/perdas via VPN/NAT
        public static int WatchdogSeconds = 10;     // de quanto em quanto tempo verifica se congelou
        private const int MinReconnectMs = 2000;
        private const int MaxReconnectMs = 30000;

        // ---- LibVLC partilhado ----
        private static readonly object _libLock = new object();
        private static LibVLC _shared;
        public static LibVLC SharedLibVLC {
            get {
                lock (_libLock) {
                    if (_shared == null) {
                        Core.Initialize();
                        _shared = new LibVLC("--no-video-title-show");
                        // erros do VLC (ex. 401 Unauthorized, connection refused) -> janela Output do VS
                        _shared.Log += (s, e) => {
                            if (e.Level == LogLevel.Error) Debug.WriteLine("[VLC] " + e.Module + ": " + e.Message);
                        };
                    }
                    return _shared;
                }
            }
        }

        // ---- estado interno ----
        private Media _media;
        private System.Windows.Forms.Timer _reconnectTimer;
        private System.Windows.Forms.Timer _watchdog;
        private int _reconnectDelayMs = MinReconnectMs;
        private long _lastTime = -1;
        private int _frozenTicks = 0;
        private volatile bool _disposing;
        private string _status = "";   // texto desenhado no painel enquanto nao ha video
        // serializa todas as chamadas nativas ao VLC deste painel (Stop/Play/Dispose)
        private readonly object _vlcLock = new object();
        public int Reconnects { get; private set; }

        public void init(string url) {
            URL = url ?? "";
            if (string.IsNullOrEmpty(this.Name)) this.Name = Guid.NewGuid().ToString();

            StopTimers();
            ReleasePlayer();

            _libvlc = SharedLibVLC;
            _mediaPlayer = new MediaPlayer(_libvlc);
            _mediaPlayer.EnableHardwareDecoding = HardwareDecoding;
            _mediaPlayer.AspectRatio = "16:9";
            _mediaPlayer.EnableMouseInput = false;   // deixa os cliques chegarem ao WinForms
            _mediaPlayer.EnableKeyInput = false;
            _mediaPlayer.Scale = 0;
            _mediaPlayer.Volume = 0;                 // mudo por defeito

            _mediaPlayer.EncounteredError += OnStreamError;
            _mediaPlayer.EndReached += OnStreamEnded;
            _mediaPlayer.Playing += OnStreamPlaying;

            this.MediaPlayer = _mediaPlayer;
            _mediaPlayer.SetMarqueeInt(VideoMarqueeOption.Enable, 1);
            _mediaPlayer.SetMarqueeInt(VideoMarqueeOption.Size, 40);
            s = 1;

            if (URL == "") return;

            _reconnectDelayMs = MinReconnectMs;
            StartStream();
            StartWatchdog();
        }

        /// <summary>
        /// Reinicia o stream (opcionalmente com novo URL) reutilizando o mesmo player.
        /// Usar em vez de MediaPlayer.Dispose() + init() no Form1.
        /// </summary>
        public void Restart(string url = null) {
            if (url != null) URL = url;
            if (!IsAlive(_mediaPlayer)) { init(URL); return; }
            StopTimers();
            _reconnectDelayMs = MinReconnectMs;
            if (string.IsNullOrEmpty(URL)) {
                var mp = _mediaPlayer;
                ThreadPool.QueueUserWorkItem(_ => { lock (_vlcLock) { try { if (IsAlive(mp)) mp.Stop(); } catch { } } });
                return;
            }
            StartStream();
            StartWatchdog();
        }

        /// <summary>
        /// Para e liberta o player em seguranca (em background). Depois disto MediaPlayer == null
        /// e init(url) cria um novo. Usar em vez de MediaPlayer.Stop()/Dispose() no Form1.
        /// </summary>
        public void Shutdown() {
            StopTimers();
            ReleasePlayer();
        }

        // ---------------------------------------------------------------------
        // Arranque / religacao
        // ---------------------------------------------------------------------
        private void StartStream() {
            var mp = _mediaPlayer;
            if (!IsAlive(mp) || string.IsNullOrEmpty(URL)) return;

            Media media;
            try {
                // '#' na password parte o URL -> escapa
                var uri = new Uri(URL.Replace("#", "%23"));
                media = new Media(_libvlc, uri);
                media.AddOption(":network-caching=" + NetworkCachingMs);
                if (RtspOverTcp) media.AddOption(":rtsp-tcp");
            }
            catch (Exception e) {
                SetStatus("URL invalido (" + Host() + "): " + e.Message);
                ShowText("URL invalido: " + e.Message);
                return;
            }
            SetStatus("A ligar " + Host() + " ...");

            var old = _media;
            _media = media;
            _lastTime = -1;
            _frozenTicks = 0;

            // Stop/Play podem bloquear -> fora da thread de UI
            ThreadPool.QueueUserWorkItem(_ => {
                try {
                    lock (_vlcLock) {
                        if (!IsAlive(mp)) return;
                        mp.Stop();
                        mp.Play(media);
                    }
                }
                catch (Exception ex) {
                    Console.WriteLine("Play falhou " + SafeUrl() + ": " + ex.Message);
                }
                finally {
                    old?.Dispose();
                }
            });
        }

        /// <summary>Agenda uma religacao (thread de UI). Ignora se ja ha uma agendada.</summary>
        private void ScheduleReconnect(string reason) {
            if (_disposing || !On || string.IsNullOrEmpty(URL) || !IsAlive(_mediaPlayer)) return;
            if (_reconnectTimer == null) {
                _reconnectTimer = new System.Windows.Forms.Timer();
                _reconnectTimer.Tick += ReconnectTick;
            }
            if (_reconnectTimer.Enabled) return;

            Console.WriteLine("Religar " + SafeUrl() + " (" + reason + ") em " + _reconnectDelayMs + " ms");
            Debug.WriteLine("Religar " + SafeUrl() + " (" + reason + ")");
            ShowText(reason + " - a religar...");
            SetStatus(reason + " - " + Host() + "\na religar em " + (_reconnectDelayMs / 1000) + " s (tentativa " + (Reconnects + 1) + ")");
            _reconnectTimer.Interval = _reconnectDelayMs;
            _reconnectTimer.Start();
        }

        private void ReconnectTick(object sender, EventArgs e) {
            _reconnectTimer.Stop();
            if (_disposing || !On) return;
            Reconnects++;
            _reconnectDelayMs = Math.Min(_reconnectDelayMs * 2, MaxReconnectMs);
            StartStream();
        }

        // ---------------------------------------------------------------------
        // Watchdog: detecta imagem congelada (Time nao avanca) ou erro silencioso
        // Stop intencional (ex. clique do meio) fica em Stopped e NAO e religado.
        // ---------------------------------------------------------------------
        private void StartWatchdog() {
            if (_watchdog == null) {
                _watchdog = new System.Windows.Forms.Timer();
                _watchdog.Tick += WatchdogTick;
            }
            _watchdog.Interval = Math.Max(2, WatchdogSeconds) * 1000;
            _watchdog.Start();
        }

        private void WatchdogTick(object sender, EventArgs e) {
            var mp = _mediaPlayer;
            if (_disposing || !On || !IsAlive(mp) || string.IsNullOrEmpty(URL)) return;

            switch (mp.State) {
                case VLCState.Playing:
                    // conta imagens mostradas (o relogio mp.Time nao avanca em algumas camaras -> falsos alarmes)
                    long frames = -1;
                    if (Monitor.TryEnter(_vlcLock)) {      // nao bloquear a UI se houver Stop/Play a decorrer
                        try {
                            var m = _media;
                            if (m != null && m.NativeReference != IntPtr.Zero) frames = m.Statistics.DisplayedPictures;
                        }
                        catch { }
                        finally { Monitor.Exit(_vlcLock); }
                    }
                    else return;
                    long t = frames > 0 ? frames : mp.Time;
                    if (_lastTime >= 0 && t == _lastTime) {
                        _frozenTicks++;
                        Debug.WriteLine("Parado? " + SafeUrl() + " (" + _frozenTicks + ")");
                        if (_frozenTicks >= 2) ScheduleReconnect("Imagem parada");   // ~2 x WatchdogSeconds sem imagens novas
                    }
                    else _frozenTicks = 0;
                    _lastTime = t;
                    break;
                case VLCState.Error:
                case VLCState.Ended:
                    ScheduleReconnect("Sem sinal");
                    break;
            }
        }

        // ---------------------------------------------------------------------
        // Eventos do VLC (correm numa thread do VLC: nao chamar o player aqui!)
        // ---------------------------------------------------------------------
        private void OnStreamError(object sender, EventArgs e) {
            Console.WriteLine("ERRO: " + SafeUrl());
            OnUi(() => ScheduleReconnect("Erro"));
        }

        private void OnStreamEnded(object sender, EventArgs e) {
            Console.WriteLine("FIM: " + SafeUrl());
            OnUi(() => ScheduleReconnect("Ligacao terminou"));
        }

        private void OnStreamPlaying(object sender, EventArgs e) {
            OnUi(() => {
                _reconnectDelayMs = MinReconnectMs;
                ShowText("");
                SetStatus("");
            });
        }

        // ---------------------------------------------------------------------
        // Utilitarios
        // ---------------------------------------------------------------------
        /// <summary>Endereco (IP:porta) do URL, sem credenciais.</summary>
        public string Host() {
            string u = URL ?? "";
            int sch = u.IndexOf("://");
            int start = sch >= 0 ? sch + 3 : 0;
            int at = u.LastIndexOf('@');
            if (at >= start) start = at + 1;
            int end = u.IndexOf('/', start);
            return end > start ? u.Substring(start, end - start) : u.Substring(start);
        }

        private void SetStatus(string text) {
            if (_status == text) return;
            _status = text ?? "";
            if (!IsDisposed) Invalidate();
        }

        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e) {
            base.OnPaint(e);
            if (string.IsNullOrEmpty(_status)) return;
            System.Windows.Forms.TextRenderer.DrawText(e.Graphics, _status, Font, ClientRectangle,
                System.Drawing.Color.White,
                System.Windows.Forms.TextFormatFlags.HorizontalCenter |
                System.Windows.Forms.TextFormatFlags.VerticalCenter |
                System.Windows.Forms.TextFormatFlags.WordBreak);
        }

        private static bool IsAlive(MediaPlayer mp) {
            return mp != null && mp.NativeReference != IntPtr.Zero;
        }

        private void OnUi(Action a) {
            if (_disposing || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        private void ShowText(string text) {
            var mp = _mediaPlayer;
            ThreadPool.QueueUserWorkItem(_ => {
                try { lock (_vlcLock) { if (IsAlive(mp)) mp.SetMarqueeString(VideoMarqueeOption.Text, text); } }
                catch { }
            });
        }

        /// <summary>URL sem utilizador/password, para logs.</summary>
        private string SafeUrl() {
            int at = URL?.LastIndexOf('@') ?? -1;
            int sch = URL?.IndexOf("://") ?? -1;
            return (at > 0 && sch >= 0 && at > sch) ? URL.Substring(0, sch + 3) + "***" + URL.Substring(at) : URL;
        }

        private void StopTimers() {
            _reconnectTimer?.Stop();
            _watchdog?.Stop();
        }

        /// <summary>Liberta o player anterior (se ainda nao foi libertado pelo Form1).</summary>
        private void ReleasePlayer() {
            var old = _mediaPlayer;
            var oldMedia = _media;
            _mediaPlayer = null;
            _media = null;
            if (old == null) { oldMedia?.Dispose(); return; }

            old.EncounteredError -= OnStreamError;
            old.EndReached -= OnStreamEnded;
            old.Playing -= OnStreamPlaying;

            if (IsAlive(old)) {
                if (ReferenceEquals(this.MediaPlayer, old)) this.MediaPlayer = null;
                ThreadPool.QueueUserWorkItem(_ => {
                    lock (_vlcLock) {
                        try { old.Stop(); old.Dispose(); } catch { }
                        oldMedia?.Dispose();
                    }
                });
            }
            else {
                oldMedia?.Dispose();
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                _disposing = true;
                StopTimers();
                _reconnectTimer?.Dispose();
                _watchdog?.Dispose();
                var mp = _mediaPlayer;
                if (mp != null) {
                    mp.EncounteredError -= OnStreamError;
                    mp.EndReached -= OnStreamEnded;
                    mp.Playing -= OnStreamPlaying;
                }
            }
            base.Dispose(disposing);
        }
    }
}
