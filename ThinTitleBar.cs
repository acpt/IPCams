using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IPCams {

    /// <summary>
    /// Barra de titulo fina para uma Form sem moldura do Windows.
    ///  - titulo + botoes minimizar / maximizar / fechar
    ///  - arrastar na barra move a janela; duplo clique maximiza/restaura
    ///  - redimensiona pela moldura fina (Border px) a volta da janela
    ///  - maximizada fica na area de trabalho (nao tapa a barra de tarefas), em qualquer monitor
    /// Uso: new ThinTitleBar(this) no construtor, depois do InitializeComponent.
    /// </summary>
    public class ThinTitleBar : NativeWindow {
        public const int Border = 4;      // moldura para redimensionar
        public const int Grip = 6;        // zona de redimensionar a partir do bordo

        private readonly Form _form;
        private readonly Panel _bar;
        private readonly Label _title;
        private readonly Button _btnMin, _btnMax, _btnClose;

        private const int WM_NCHITTEST = 0x84, WM_GETMINMAXINFO = 0x24, WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCLIENT = 1, HTCAPTION = 2;
        private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MINMAXINFO {
            public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)] private struct MONITORINFO {
            public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags;
        }

        public ThinTitleBar(Form form) {
            _form = form;

            Font f = new Font("Segoe UI", 8.25f);
            int h = Math.Max(18, f.Height + 6);

            _bar = new Panel { Dock = DockStyle.Top, Height = h, BackColor = Color.FromArgb(32, 32, 32) };
            _title = new Label {
                Dock = DockStyle.Fill, ForeColor = Color.Gainsboro, Font = f,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0),
                AutoEllipsis = true, Text = form.Text
            };
            _btnClose = MakeButton("✕", h, Color.FromArgb(200, 40, 40));   // X
            _btnMax = MakeButton("□", h, Color.FromArgb(70, 70, 70));      // quadrado
            _btnMin = MakeButton("–", h, Color.FromArgb(70, 70, 70));      // traco
            _btnClose.Click += (s, e) => _form.Close();
            _btnMax.Click += (s, e) => ToggleMax();
            _btnMin.Click += (s, e) => _form.WindowState = FormWindowState.Minimized;

            // ordem do Dock: Fill primeiro, depois os botoes da direita para a esquerda
            _bar.Controls.Add(_title);
            _bar.Controls.Add(_btnMin);
            _bar.Controls.Add(_btnMax);
            _bar.Controls.Add(_btnClose);

            _bar.MouseDown += Bar_MouseDown;
            _title.MouseDown += Bar_MouseDown;

            _form.FormBorderStyle = FormBorderStyle.None;
            _form.Padding = new Padding(Border);
            _form.Controls.Add(_bar);
            _bar.SendToBack();                          // a barra e encaixada primeiro (em cima), o resto ocupa o que sobra
            _form.TextChanged += (s, e) => _title.Text = _form.Text;
            _form.Resize += (s, e) => UpdateState();

            if (_form.IsHandleCreated) AssignHandle(_form.Handle);
            _form.HandleCreated += (s, e) => AssignHandle(_form.Handle);
            _form.HandleDestroyed += (s, e) => ReleaseHandle();
            UpdateState();
        }

        private Button MakeButton(string text, int h, Color hover) {
            var b = new Button {
                Text = text, Dock = DockStyle.Right, Width = h + 12, Height = h,
                FlatStyle = FlatStyle.Flat, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(32, 32, 32),
                Font = new Font("Segoe UI Symbol", 8f), TabStop = false, Margin = Padding.Empty, Padding = Padding.Empty
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = hover;
            return b;
        }

        private void Bar_MouseDown(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks > 1) { ToggleMax(); return; }                  // duplo clique: maximiza / restaura
            ReleaseCapture();
            SendMessage(_form.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);  // arrastar (tambem tira de maximizada)
        }

        private void ToggleMax() {
            _form.WindowState = _form.WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        private void UpdateState() {
            bool max = _form.WindowState == FormWindowState.Maximized;
            _form.Padding = max ? Padding.Empty : new Padding(Border);
            _btnMax.Text = max ? "❐" : "□";   // restaurar / maximizar
        }

        protected override void WndProc(ref Message m) {
            if (m.Msg == WM_GETMINMAXINFO) {
                // maximizada = area de trabalho do monitor onde esta (sem tapar a barra de tarefas)
                base.WndProc(ref m);
                IntPtr mon = MonitorFromWindow(m.HWnd, MONITOR_DEFAULTTONEAREST);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi)) {
                    var mmi = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
                    mmi.ptMaxPosition.X = mi.rcWork.Left - mi.rcMonitor.Left;
                    mmi.ptMaxPosition.Y = mi.rcWork.Top - mi.rcMonitor.Top;
                    mmi.ptMaxSize.X = mi.rcWork.Right - mi.rcWork.Left;
                    mmi.ptMaxSize.Y = mi.rcWork.Bottom - mi.rcWork.Top;
                    Marshal.StructureToPtr(mmi, m.LParam, false);
                }
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);

            if (m.Msg == WM_NCHITTEST && (int)m.Result == HTCLIENT && _form.WindowState == FormWindowState.Normal) {
                long lp = m.LParam.ToInt64();
                Point p = _form.PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int w = _form.ClientSize.Width, h = _form.ClientSize.Height;
                bool left = p.X < Grip, right = p.X >= w - Grip, top = p.Y < Grip, bottom = p.Y >= h - Grip;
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
}
