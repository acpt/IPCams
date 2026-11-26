using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IPCams {

    /// <summary>
    /// Janela solta para uma camara: sem barra de titulo, arrasta-se pelo video
    /// e redimensiona-se pela moldura fina (Border px).
    /// Duplo clique maximiza/restaura (tratado no Form1); Esc restaura.
    /// </summary>
    public class DetachedWindow : Form {
        public const int Border = 4;   // moldura visivel
        public const int Grip = 12;    // zona junto ao bordo (tambem por cima do video) que redimensiona

        private const int WM_NCHITTEST = 0x84;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCLIENT = 1, HTCAPTION = 2;
        private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>O utilizador acabou de arrastar a janela (mover, nao redimensionar).</summary>
        public event EventHandler MovedByUser;
        private Size _sizeAtBegin;

        protected override void OnResizeBegin(EventArgs e) {
            _sizeAtBegin = Size;
            base.OnResizeBegin(e);
        }

        protected override void OnResizeEnd(EventArgs e) {
            base.OnResizeEnd(e);
            if (Size == _sizeAtBegin) MovedByUser?.Invoke(this, EventArgs.Empty);
        }

        public DetachedWindow() {
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.DimGray;              // cor da moldura
            Padding = new Padding(Border);
            MinimumSize = new Size(160, 90);
            KeyPreview = true;
            ShowInTaskbar = true;                   // Text continua a aparecer na barra de tarefas / Alt+Tab
        }

        /// <summary>
        /// Codigo HT (HTLEFT, HTBOTTOMRIGHT, ...) se o ponto do ecra estiver junto a um bordo, senao HTCLIENT.
        /// </summary>
        public int EdgeHit(Point screen) {
            if (WindowState != FormWindowState.Normal) return HTCLIENT;
            Point p = PointToClient(screen);
            int w = ClientSize.Width, h = ClientSize.Height;
            int g = Math.Min(Grip, Math.Min(w, h) / 4);
            bool left = p.X < g, right = p.X >= w - g;
            bool top = p.Y < g, bottom = p.Y >= h - g;
            if (top && left) return HTTOPLEFT;
            if (top && right) return HTTOPRIGHT;
            if (bottom && left) return HTBOTTOMLEFT;
            if (bottom && right) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (top) return HTTOP;
            if (bottom) return HTBOTTOM;
            return HTCLIENT;
        }

        /// <summary>Cursor de redimensionar para o codigo HT (ou Default).</summary>
        public static Cursor CursorFor(int ht) {
            switch (ht) {
                case HTLEFT: case HTRIGHT: return Cursors.SizeWE;
                case HTTOP: case HTBOTTOM: return Cursors.SizeNS;
                case HTTOPLEFT: case HTBOTTOMRIGHT: return Cursors.SizeNWSE;
                case HTTOPRIGHT: case HTBOTTOMLEFT: return Cursors.SizeNESW;
                default: return Cursors.Default;
            }
        }

        /// <summary>Se o rato estiver junto a um bordo comeca a redimensionar e devolve true.</summary>
        public bool TryBeginResize(Point screen) {
            int ht = EdgeHit(screen);
            if (ht == HTCLIENT) return false;
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)ht, IntPtr.Zero);
            return true;
        }

        /// <summary>Comeca a arrastar a janela (chamar no MouseMove com o botao esquerdo em baixo).</summary>
        public void BeginDrag() {
            if (WindowState != FormWindowState.Normal) return;
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            // maximizada: sem moldura
            Padding = WindowState == FormWindowState.Maximized ? new Padding(0) : new Padding(Border);
        }

        /// <summary>Ctrl+Z numa janela solta (o Form1 faz o undo).</summary>
        public static event Action UndoRequested;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == (Keys.Control | Keys.Z)) { UndoRequested?.Invoke(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape && WindowState == FormWindowState.Maximized) {
                WindowState = FormWindowState.Normal;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        // redimensionar pela moldura (a camara ocupa o resto, por isso so a moldura chega aqui)
        protected override void WndProc(ref Message m) {
            base.WndProc(ref m);
            if (m.Msg != WM_NCHITTEST || WindowState != FormWindowState.Normal) return;
            if ((int)m.Result != HTCLIENT) return;

            long lp = m.LParam.ToInt64();
            Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            int g = Grip;
            bool left = p.X < g, right = p.X >= ClientSize.Width - g;
            bool top = p.Y < g, bottom = p.Y >= ClientSize.Height - g;

            if (top && left) m.Result = (IntPtr)HTTOPLEFT;
            else if (top && right) m.Result = (IntPtr)HTTOPRIGHT;
            else if (bottom && left) m.Result = (IntPtr)HTBOTTOMLEFT;
            else if (bottom && right) m.Result = (IntPtr)HTBOTTOMRIGHT;
            else if (left) m.Result = (IntPtr)HTLEFT;
            else if (right) m.Result = (IntPtr)HTRIGHT;
            else if (top) m.Result = (IntPtr)HTTOP;
            else if (bottom) m.Result = (IntPtr)HTBOTTOM;
        }
    }
}
