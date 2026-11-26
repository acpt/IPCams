using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibVLCSharp.Shared;
using Tools;

namespace IPCams {
    public partial class Form1 : Form {
        int errorCount = 0;
        public string nullVideo = "";
        //string nullVideo = "http://194.208.13.28:90/cgi-bin/faststream.jpg?stream=half&fps=15&rand=COUNTER";
        //string VIDEO_URL1 = "";
        //string VIDEO_URL2 = "";
        //ibVLC _libvlc;
        //MediaPlayer _mediaPlayer1;
        //MediaPlayer _mediaPlayer2;
        static List<Janela> cam = new List<Janela>();
        //Panel[] panel = null;

        //from args or param file... or added and saved
        List<string> Loadipcams = new List<string>(); // { 
            //"rtsp://user:pass@[c0-c9-e3-dd-0c-00]:554/stream1",
            //"rtsp://user:pass@[28-ee-52-93-33-e0]:554/stream1",
            //"rtsp://user:pass@dns.com:554/cam/realmonitor?channel=1&subtype=1",
        //};
        static System.Windows.Forms.Timer checkTimer = new System.Windows.Forms.Timer();

        string titulo;
        ThinTitleBar _titleBar;

        // sem moldura do Windows, mas o icone da barra de tarefas continua a minimizar/restaurar
        protected override CreateParams CreateParams {
            get {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x00020000;   // WS_MINIMIZEBOX
                return cp;
            }
        }
        public Form1() {
            InitializeComponent();
            AddExtraMenuItems();
            _titleBar = new ThinTitleBar(this);        // barra de titulo fina (sem a do Windows)
            DetachedWindow.UndoRequested += Undo;      // Ctrl+Z numa janela solta
            this.Shown += (s, e) => RestoreDetached();   // depois da grelha estar feita
            Assembly assembly = typeof(LibVLC).Assembly;
            Version ver = assembly.GetName().Version;

            titulo = "IPCams 261117 - VLCSharp " + ver;
            this.AllowDrop = true;
            this.Text = titulo;
            this.Refresh();

            Funcs.LoadCfg(ref Loadipcams);

            if (Loadipcams.Count == 0) AddCam(-1);

            LoadCams(); 
            //DoGrid(); wait for resize ?
            SetCamsMenu();

            //checkTimer.Tick += new EventHandler(VerificaCams);
            //checkTimer.Interval = 10 * 1000;
            //checkTimer.Start();
        }

        public void SetCamsMenu(int delta = 0) {
            // remove sempre todas as entradas antigas (a lista de camaras pode ter mudado de tamanho)
            foreach (ToolStripMenuItem it in camToolStripMenuItem) contextMenuStrip1.Items.Remove(it);
            camToolStripMenuItem.Clear();

            for (int i = 0; i < cam.Count; i++) {
                if (string.IsNullOrEmpty(cam[i].Text)) continue;     // espacos vazios nao aparecem
                ToolStripMenuItem it = new ToolStripMenuItem();
                it.Name = "camToolStripMenuItem" + i;
                it.Size = new System.Drawing.Size(180, 22);
                it.Text = CamItemText(i, cam[i]);
                it.Tag = cam[i];                                       // a camara, nao o numero (que muda)
                camToolStripMenuItem.Add(it);
                contextMenuStrip1.Items.Add(it);
            }
        }
        public static string CamItemText(int i, Janela j) {
            return "Camera " + (i + 1) + " " + (j.On ? "on" : "off") + (j.Detached ? " [detached]" : "") + "  " + GetDom(j.Text);
        }

        public static string GetDom(string text) {
            string rt = "";
            int i1 = text.IndexOf("@");
            if (i1 != -1) {
                int i2 = text.IndexOf(":", i1);
                if (i2 != -1) {
                    rt = text.Substring(i1 + 1, i2 - i1 - 1);
                }
            }
            return rt;
        }
        public static string GrokCmd(string cmd) {
            string ip = cmd;
  
            int i = cmd.IndexOf("[");
            if (i > 0) {
                string mac = cmd.Substring(i + 1, cmd.IndexOf("]") - i - 1);
                if (mac.IndexOf("-")<0 && mac.Length==12) {
                    mac = mac.Insert(10, "-").Insert(8, "-").Insert(6, "-").Insert(4, "-").Insert(2, "-");
                }
                if (mac.Length != 17) return "";
                //IPTools.AutoClosingMessageBox.Show("[" + mac + "]","Procurando...",3000);
                //Funcs.MessageBoxTimeout((System.IntPtr)0, "[" + mac + "]" , "Procura de Mac's", 0, 0, 2000);

                //ip = Tools.ARP.GetIPfromMAC(mac); 6c 4c bc a6 a8 fb
                ip = IPMacMapper.FindIPFromMacAddress(mac);
                //Funcs.Ping255("192.168.1.1");
                if (ip == "") {
                    Tools.AutoClosingMessageBox.Show("Falhou a procura do mac address [" + mac + "] ! A acordar o Arp","...",5000);
                    //string localIP = IPFuncs.GetLocalIPAddress();
                    //IPFuncs.Ping255(localIP);
                    //Thread.Sleep(7000);
                    ////segunda tentativa
                    //ip = Tools.ARP.GetIPfromMAC(mac);
                    //if (ip == "") { //
                    //    Tools.AutoClosingMessageBox.Show("Não encontrado, tente sair e voltar a entrar", "Procura de Mac's", 5000);
                    //    ip = "127.0.0.1";
                    //}

                }
                 ip = cmd.Substring(0, cmd.IndexOf("[")) + ip + cmd.Substring(cmd.IndexOf("]") + 1);
            }
            return ip;
        }


        private void Form1_Load(object sender, EventArgs e) {
            this.WindowState = Properties.Settings.Default.F1State;

            // we don't want a minimized window at startup
            if (this.WindowState == FormWindowState.Minimized) this.WindowState = FormWindowState.Normal;

            this.Location = Properties.Settings.Default.F1Location;
            this.Size = Properties.Settings.Default.F1Size;
        }

        bool _closing = false;

        private void Form1_Closing(object sender, FormClosingEventArgs e) {
            SaveDetached();   // guarda posicao das janelas soltas antes de as fechar
            Funcs.SaveCfg(cam);   // e a lista de camaras, antes de qualquer janela ser destruida
            _closing = true;
            foreach (Janela c in cam.ToArray()) {
                if (c.DetachedForm != null) c.DetachedForm.Close();
            }
            Properties.Settings.Default.F1State = this.WindowState;
            if (this.WindowState == FormWindowState.Normal) {
                // save location and size if the state is normal
                Properties.Settings.Default.F1Location = this.Location;
                Properties.Settings.Default.F1Size = this.Size;
            }
            else {
                // save the RestoreBounds if the form is minimized or maximized!
                Properties.Settings.Default.F1Location = this.RestoreBounds.Location;
                Properties.Settings.Default.F1Size = this.RestoreBounds.Size;
            }

            // don't forget to save the settings
            Properties.Settings.Default.Save();
        }

        int DragFrom=-1;

        private void videoView_DragEnter(object sender, EventArgs e) { //not working
            if (FullScreen) return;
            Janela j = (Janela)sender;
            DragEventArgs me = (DragEventArgs)e;
            int i = cam.FindIndex(c => c.Name == j.Name);
            DragFrom = i;
            Console.WriteLine("Entrou:" + i );
            me.Effect = DragDropEffects.Move;
        }

        private void videoView_DragDrop(object sender, EventArgs e) { //not working
            if (FullScreen) return;
            Janela j = (Janela)sender;
            DragEventArgs me = (DragEventArgs)e;
            int i = cam.FindIndex(c => c.Name == j.Name);
            Console.WriteLine("Entrou:" + DragFrom + " saiu:" + i);
            DragFrom = i;
        }


        public LibVLC _libvlc;

        private void videoView_MouseWheel(object sender, EventArgs e) {
            double sx = 0.025;

            Janela j = (Janela)sender;
            MouseEventArgs me = (MouseEventArgs)e;
            int i = cam.FindIndex(c => c.Name == j.Name);
            MediaPlayer mp = cam[i].MediaPlayer;
            uint n =0; uint w=0; uint h=0;           
            mp.Size(n, ref w, ref h); //Tamanho real do video
            if (w == 0 || h == 0) {
                w = 1920; h = 1080;
            }
            if (mp==null) {
                //return;
                string URL = cam[i].URL;
                if (URL is null || URL == "") return;
                errorCount++;
                this.Text = titulo + "  stops:" + errorCount;
                this.Refresh();
                Uri _url = new Uri(URL.Replace("#", "%23"));
                mp.Play( new Media(_libvlc, _url));
                w = 1920; h = 1080;
            }
            int vw=cam[i].Width; int vh=cam[i].Height; //tamanho da janela 

            int ox,oy,ow,oh;
            int x = 0; int y = 0; double s = 1;

            string cg = mp.CropGeometry;
            //if (cg==null || cg=="0x0+0+0") {
            //    mp.Size(n, ref w, ref h);
            //    if (w== 0 || h==0) {
            //        w = 1920; h = 1080;
            //    }
            //    mp.CropGeometry = "1920x1080+0+0";
            //    cg = mp.CropGeometry;
            //}

            if (cg!=null) {
                //restaura "x" "y" e tamanhos para calcular o "s" dos settings anteriores
                oy = Convert.ToInt32(cg.Substring(cg.LastIndexOf("+") + 1 ));
                ox = Convert.ToInt32(cg.Substring(cg.IndexOf("+") + 1, cg.LastIndexOf("+") - cg.IndexOf("+") - 1));

                ow = Convert.ToInt32(cg.Substring(0, cg.IndexOf("x"))) - ox;
                oh = Convert.ToInt32(cg.Substring(cg.IndexOf("x") + 1, cg.IndexOf("+") - cg.IndexOf("x") - 1)) - oy;
                
                //restaura s - para a escala
                s = (double)(ow) / (double)w;

                //ou var stored...
                s = cam[i].s;
                x = cam[i].x;
                y = cam[i].y;
            }

            // calcula margem negra
            int Vvw = vw; int Vvh = vh; int vx = 0; int vy = 0;
            if (vw * (9f / 16f) / vh > 1) {
                Vvw = (int)(vh * (16f / 9f));
                vx = (vw - Vvw) / 2;
            }
            else {
                Vvh = (int)(vw * (9f / 16f)); ;
                vy = (vh - Vvh) / 2;
            }

            if (me.Delta > 0) s = s - sx; else s = s + sx;

            if (s < 0.1 ) { s = 0.1; }
            if (s > 1) { s = 1;  x = 0; y = 0;}

            // h e w correspondentes a e<s>cala
            cam[i].w = (int)(w * s);
            cam[i].h = (int)(h * s);

            // traduz para a posicao real no video e retira metade da dimencao para centrar
            x = x + (int)(Math.Round((double)(me.X - vx) - (int)((double)Vvw / 2)) * s);
            y = y + (int)(Math.Round((double)(me.Y - vy) - (int)((double)Vvh / 2)) * s);

            //corrige (x,y) fora de janela
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            if (x + cam[i].w > w) x = (int)w - cam[i].w;
            if (y + cam[i].h > h) y = (int)h - cam[i].h;

            cam[i].s = s;
            cam[i].x = x;
            cam[i].y = y;
           
            string CropStr = (cam[i].w + x) + "x" + (cam[i].h + y) + "+" + x + "+" + y;
            Console.WriteLine("w" + w + "x" + h + "  (" + me.X + ", " + me.Y + ") " + "  (" + x + ", " + y + ") ");
            mp.CropGeometry = CropStr;
            //Console.WriteLine("w" + w +"x" + h + "  (" + x + ", " + y + ")  Delta:" + me.Delta + " s=" + (double)s + "   CROP= "+ cg + " " + CropStr);
        }


        bool MouseDown = false;
        Point startPos;
        Point currentPos;
        int startJan=-1;

        Point _downPos;   // onde o botao foi carregado (ecra) - para arrastar janelas soltas

        private void videoView_MouseMove(object sender, System.Windows.Forms.MouseEventArgs e) {
            Janela jm = (Janela)sender;
            DetachedWindow dw = jm.DetachedForm as DetachedWindow;
            if (jm.Detached && dw != null && e.Button == MouseButtons.None) {
                jm.Cursor = DetachedWindow.CursorFor(dw.EdgeHit(Cursor.Position));   // mostra que se pode redimensionar
                return;
            }
            if (jm.Detached && MouseDown && e.Button == MouseButtons.Left) {
                Point p = Cursor.Position;
                if (Math.Abs(p.X - _downPos.X) > 4 || Math.Abs(p.Y - _downPos.Y) > 4) {
                    MouseDown = false;                       // nao e clique nem troca de camaras
                    dw?.BeginDrag();
                }
                return;
            }
            if (FullScreen) return;
            if (MouseDown) {
                this.Cursor = Cursors.SizeAll;
            }
        }
        private void videoView_MouseUp(object sender, System.Windows.Forms.MouseEventArgs e) {
            if (FullScreen) return;
            this.Cursor = Cursors.Default;
            bool wasDown = MouseDown;
            MouseDown = false;
            Janela j = (Janela)sender;
            if (j.Detached) return;                          // janela solta: nao troca posicoes na grelha
            int i = cam.FindIndex(c => c.Name == j.Name);

            // largou fora da janela principal -> solta a camara nesse sitio
            if (wasDown && e.Button == MouseButtons.Left && i >= 0 && !this.Bounds.Contains(Cursor.Position)) {
                DetachCam(i);                                // abre junto ao rato
                return;
            }

            int dw = 0;
            int dh = 0;

            int w = j.Width;  //deve ser o tamanho da mae a dividir pelas posicoes x
            int h = j.Height; //deve ser o tamanho da mae a dividir pelas posicoes y
            dw = e.X/w; dh = e.Y/h;
            if (e.X < 0) dw = dw - 1;
            if (e.Y < 0) dh = dh - 1;
            int nc = j.c + dw;
            int nr = j.r + dh;
            Console.WriteLine("dw:" + dw + " dh:" + dh);
            Console.WriteLine("nw:" + nc + " nh:" + nr);
            if (dw!=0 || dh!=0) { // mexeu
                //se dentro troca posicao 
                Janela store = new Janela();
                store = j; //bool found= false;   
                for (int n = 0;n < cam.Count; n++) {
                    if (cam[n].On == true & cam[n].c == nc & cam[n].r == nr) { 
                        PushUndo();
                        //string name = cam[i].Name; //é preciso ?
                        cam[i] = cam[n];
                        //cam[i].Name = store.Name;
                        cam[n] = store;
                        //cam[n].Name = name;
                        //found = true;
                        DoGrid(false,true);
                        break;
                    }
                }
                //if (!found) {
                //    cria cameras para mover
                //}
            }
        }
        private void videoView_MouseDown(object sender, System.Windows.Forms.MouseEventArgs e) {
            _downPos = Cursor.Position;
            Janela jd = (Janela)sender;
            if (jd.Detached && e.Button == MouseButtons.Left &&
                jd.DetachedForm is DetachedWindow dwin && dwin.TryBeginResize(Cursor.Position)) {
                MouseDown = false;                           // a redimensionar, nao e clique
                return;
            }
            if (FullScreen && !jd.Detached) return;
            MouseDown = true;
            //currentPos = e.Location;

            //switch (e.Button) {
            //    case MouseButtons.Left:
            //        MouseDown = "L";
            //        Janela j = (Janela)sender;
            //        string camera = j.Name;
            //        int i = Convert.ToInt32(camera.Substring(camera.IndexOf(" ") + 1));
            //        startJan = i;
            //        break;
            //    case MouseButtons.Right:
            //        MouseDown = "R";
            //        break;
            //    case MouseButtons.Middle:
            //        MouseDown = "M";
            //        break;
            //    case MouseButtons.XButton1:
            //        MouseDown = "X1";
            //        break;
            //    case MouseButtons.XButton2:
            //        MouseDown = "X2";
            //        break;
            //    case MouseButtons.None:
            //    default:
            //        break;
            //}
        }

        bool FullScreen = false;

        private void videoView_MouseDoubleClick(object sender, System.Windows.Forms.MouseEventArgs e) {
            //_mediaPlayer1.SetAudioTrack(1);
            Janela jd = (Janela)sender;
            if (jd.Detached && jd.DetachedForm != null) {   // janela solta: maximiza / restaura
                var f = jd.DetachedForm;
                f.WindowState = f.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                return;
            }
            FullScreen = !FullScreen;
            if (FullScreen) {
                MouseEventArgs me = (MouseEventArgs)e;

                Janela j = (Janela)sender;
                int i = cam.FindIndex(c => c.Name == j.Name);
                //int i = Convert.ToInt32(camera.Substring(camera.IndexOf(" ") + 1));
                DoGrid(false,false, i);
                //mete este em modo de sobreposicao
            }
            else DoGrid();
        }

        private void videoView_MouseClick(object sender, System.Windows.Forms.MouseEventArgs e) {
            //_mediaPlayer1.SetAudioTrack(1);
            if (FullScreen) return;
            MouseEventArgs me = (MouseEventArgs)e;

            Janela j = (Janela)sender;
            int i = cam.FindIndex(c => c.Name == j.Name);
            startJan = i;
            MediaPlayer mp = cam[i].MediaPlayer;
            if (mp==null) return;

            switch (me.Button) {

                case MouseButtons.Left:
                    // Left click

                    uint n = 0; uint w = 0; uint h = 0;
                    mp.Size(n, ref w, ref h); //Tamanho real do video
                    // descobre a barra preta H ou V
                    int vw = cam[i].Width; int vh = cam[i].Height; //tamanho da janela 

                    // calcula margem negra
                    int Vvw=vw; int Vvh= vh; int vx=0; int vy=0;
                    if (vw * (9f / 16f) / vh > 1 ) {
                        Vvw = (int)(vh * (16f / 9f));
                        vx = (vw-Vvw) / 2 - 1;
                        //Console.WriteLine("Desvio horizontal  " + f(Vvw) + " :  subtrair vx " + vx);
                    }
                    else {
                        Vvh = (int)(vw * (9f / 16f)); ;
                        vy = (vh - Vvh) / 2 - 1;
                        //Console.WriteLine("Devio vertical  " + f(Vvh) + " : subtrair  vy " + vy);
                    }

                    int x = 0; int y = 0; double s = 1;

                    s = cam[i].s;
                    x = cam[i].x;
                    y = cam[i].y;

                    Console.WriteLine("Pos. Entrada  (" + f(x) + ", " + f(y) + ")  Rato:" + me.X + "," + me.Y);
                    Console.WriteLine("da janela total      " + f(vw) +  " :" + f(vh) +  " ");

                    // traduz para a posicao real no video e retira metade da dimencao para centrar
                    x = x + (int)(Math.Round((double)(me.X-vx) - (int)((double)Vvw / 2)) * s);
                    y = y + (int)(Math.Round((double)(me.Y-vy) - (int)((double)Vvh / 2)) * s);

                    //corrige (x,y) fora de janela
                    if (x < 0) x = 0;
                    if (y < 0) y = 0;
                    if (x + cam[i].w > w) x = (int)w - cam[i].w;
                    if (y + cam[i].h > h) y = (int)h - cam[i].h;

                    cam[i].x = x;
                    cam[i].y = y;

                    //Console.WriteLine("rw:" + w + " rh:" + h + "  Saida Rato :" + x + "," + y);
                    //Console.WriteLine("");

                    string CropStr = (cam[i].w + x) + "x" + (cam[i].h + y) + "+" + x + "+" + y;
                    mp.CropGeometry = CropStr;
                    break;

                case MouseButtons.Right:
                    break;
                case MouseButtons.Middle:
                    mp.Stop();
                    break;
            }
        }

        string f(double n) {
            return String.Format("{0,3}", n);
        }

        private void ContextMenuStrip_click(object sender, ToolStripItemClickedEventArgs e) {
            ContextMenuStrip cm = (ContextMenuStrip)sender;
            Janela src = cm.SourceControl as Janela;
            int i = src != null ? cam.IndexOf(src) : -1;           // pela propria janela, nao pelo nome

            contextMenuStrip1.Hide();
            if (FullScreen) return;

            // lista de camaras (on/off): cada entrada guarda a sua camara no Tag
            if (e.ClickedItem.Tag is Janela tc) {
                if (!cam.Contains(tc)) { SetCamsMenu(); return; }
                PushUndo();
                if (tc.On) ReattachCam(tc);
                tc.On = !tc.On;
                if (!tc.On) tc.Shutdown();                           // ao ligar, o DoGrid faz o init
                DoGrid(false, true);
                SetCamsMenu();
                Funcs.SaveCfg(cam);
                return;
            }

            // os restantes comandos (menos Add Cam / Restart All) precisam de uma camara valida
            string cmd = e.ClickedItem.Text;
            if ((i < 0 || i >= cam.Count) && cmd != "Add Cam" && cmd != "Restart All") return;
            //camToolStripMenuItem[i].BackColor = Color.Brown;


            string camRstp = "";
            switch (e.ClickedItem.Text) {
            case "Add Cam":
                camRstp = "rtsp://";
                if (Tools.Funcs.ShowDialog(ref camRstp, "Add Camera") == DialogResult.OK) {
                    camRstp = (camRstp ?? "").Trim();
                    if (camRstp == "" || camRstp == "rtsp://") break;   // nada escrito
                    PushUndo();
                    Janela nova = new Janela();
                    cam.Insert(i + 1, nova);
                    // guarda o texto original (com [mac]); o GrokCmd e feito no init pelo DoGrid
                    JanelaDefaults(nova, camRstp);
                    DoGrid(false, true);   // reconstroi a grelha sem reiniciar as outras camaras
                    SetCamsMenu();
                    Tools.Funcs.SaveCfg(cam);
                }
                break;
            case "Del Cam":
                camRstp = "Delete Cam[" + cam[i].Text +  "] ? ";
                if (Tools.Funcs.ShowDialog(ref camRstp, "Atention", false)==DialogResult.OK) {
                    PushUndo();
                    ReattachCam(cam[i]);
                    cam[i].Shutdown();
                    cam.Remove(cam[i]);
                    DoGrid(false, true);   // nao reinicia as outras camaras
                    SetCamsMenu();
                }
            break;
            case "Edit Cam":
                camRstp = cam[i].Text;
                if (Tools.Funcs.ShowDialog(ref camRstp, "Edit") == DialogResult.OK) {
                    PushUndo();
                    cam[i].Text = camRstp;
                    cam[i].Restart(GrokCmd(camRstp));
                    //DoGrid(true);
                    Tools.Funcs.SaveCfg(cam);
                }
                break;
            case "Move Up":
                // usado como "HW decoding ON": so tem efeito ao reiniciar o stream
                if (cam[i].MediaPlayer != null) {
                    cam[i].MediaPlayer.EnableHardwareDecoding = true;
                    cam[i].Restart();
                }
                //if (i > 0) {
                //    Janela store = new Janela();
                //    store = cam[i];
                //    bool go = true;
                //    int ii = i;
                //    while (go) {
                //        if (ii - 1 >= 0) {
                //            if (cam[ii - 1].On) {
                //                cam[i] = cam[ii-1];
                //                cam[ii - 1] = store;
                //                go = false;
                //            }
                //            else ii--;
                //        }
                //        else { go = false; }
                //    }
                //    DoGrid(true);
                //    SetCamsMenu();
                //}
            break;
            case "Move Down":
                // usado como "HW decoding OFF": so tem efeito ao reiniciar o stream
                if (cam[i].MediaPlayer != null) {
                    cam[i].MediaPlayer.EnableHardwareDecoding = false;
                    cam[i].Restart();
                }

                //if (i < cam.Count - 1) {
                //    Janela store = new Janela();
                //    store = cam[i];
                //    bool go = true;
                //    int ii = i;
                //    while (go) {
                //        if (ii + 1 < cam.Count - 1) {
                //            if (cam[ii + 1].On) {
                //                cam[i] = cam[ii + 1];
                //                cam[ii + 1] = store;
                //                go = false;
                //            }
                //            else ii++;
                //        }
                //        else { go = false; }
                //    }
                //    DoGrid(true);
                //    SetCamsMenu();            
                //}
            break;
            case "Mute/UnMute":
                if (cam[i].MediaPlayer == null) break;
                if (cam[i].MediaPlayer.Volume == 0) {
                    cam[i].MediaPlayer.Volume = 100;
                }
                else {
                    cam[i].MediaPlayer.Volume = 0;
                }
                break;
            case "Restart All":
                //cam[i].MediaPlayer.Stop();
                foreach (var c in cam) {
                    if (c.URL != "" && c.On) {
                        c.Restart(GrokCmd(c.Text));
                    }
                }
                break;
            case "Restart":
                cam[i].Restart(GrokCmd(cam[i].Text));
                break;
            case "Detach":
                DetachCam(i);
                break;
            case "Attach":
                ReattachCam(cam[i]);
                break;
            case "HW On/Off":
                if (cam[i].MediaPlayer != null) {
                    cam[i].MediaPlayer.EnableHardwareDecoding = !cam[i].MediaPlayer.EnableHardwareDecoding;
                    cam[i].Restart();   // so tem efeito ao reiniciar o stream
                }
                break;
            case "Off":
                PushUndo();
                ReattachCam(cam[i]);
                cam[i].On = false;
                if (cam[i].Text == "") {
                    cam[i].Shutdown();
                    cam.RemoveAt(i);
                    DoGrid(false, true);
                    SetCamsMenu();
                }
                else {
                    cam[i].Shutdown();   // camara desligada deixa de receber o stream
                    DoGrid(false, true);
                    SetCamsMenu();
                }
                break;
            default:
                break;
            }
        }

        // ---------------------------------------------------------------------
        // Janelas soltas (Detach / Attach)
        // ---------------------------------------------------------------------
        ToolStripMenuItem detachToolStripMenuItem;
        ToolStripMenuItem hwToolStripMenuItem;

        void AddExtraMenuItems() {
            detachToolStripMenuItem = new ToolStripMenuItem("Detach");
            hwToolStripMenuItem = new ToolStripMenuItem("HW On/Off");
            int pos = contextMenuStrip1.Items.IndexOf(toolStripMenuItem1);          // a seguir a "Off"
            contextMenuStrip1.Items.Insert(pos + 1, detachToolStripMenuItem);
            pos = contextMenuStrip1.Items.IndexOf(muteToolStripMenuItem);           // a seguir a "Mute/UnMute"
            contextMenuStrip1.Items.Insert(pos + 1, hwToolStripMenuItem);
            contextMenuStrip1.Opening += (s, e) => {
                SetCamsMenu();                                       // sempre atualizada
                Janela j = contextMenuStrip1.SourceControl as Janela;
                detachToolStripMenuItem.Text = (j != null && j.Detached) ? "Attach" : "Detach";
            };
        }

        /// <summary>Tira a camara da grelha para uma janela propria (o stream continua, nao reinicia).</summary>
        /// <param name="bounds">posicao/tamanho a usar (Rectangle.Empty = junto ao rato)</param>
        void DetachCam(int i, Rectangle bounds = default(Rectangle), bool maximized = false) {
            if (i < 0 || i >= cam.Count) return;
            Janela j = cam[i];
            if (j.Detached) { j.DetachedForm?.Activate(); return; }
            if (string.IsNullOrEmpty(j.Text)) return;          // janela vazia de enchimento

            Size sz = (j.Width > 200 && j.Height > 120) ? j.Size : new Size(640, 360);
            DetachedWindow f = new DetachedWindow();
            f.Text = "IPCams - Camera " + (i + 1) + "  " + GetDom(j.Text);   // so na barra de tarefas / Alt+Tab
            f.Icon = this.Icon;
            f.StartPosition = FormStartPosition.Manual;
            f.ClientSize = new Size(sz.Width + 2 * DetachedWindow.Border, sz.Height + 2 * DetachedWindow.Border);
            if (bounds.Width > 50 && bounds.Height > 50) {
                f.Bounds = bounds;                              // ultima posicao guardada
            }
            else {
                Point p = Cursor.Position;
                f.Location = new Point(Math.Max(0, p.X - sz.Width / 2), Math.Max(0, p.Y - 20));
            }
            if (maximized) f.WindowState = FormWindowState.Maximized;

            j.Detached = true;
            j.DetachedForm = f;
            tableLayoutPanel1.Controls.Remove(j);
            f.Controls.Add(j);                                  // Dock = Fill
            f.FormClosing += (s, e) => OnDetachedClosing(j);
            f.MovedByUser += (s, e) => BeginInvoke(new Action(() => OnDetachedMoved(j)));
            f.Show();
            if (j.On && j.MediaPlayer == null) j.init(GrokCmd(j.Text));   // ex. ao reabrir no arranque

            DoGrid(false, true);                                // reorganiza a grelha sem esta camara
            SetCamsMenu();
        }

        /// <summary>Volta a por a camara na grelha (fecha a janela solta).</summary>
        void ReattachCam(Janela j) {
            if (j == null || !j.Detached || j.DetachedForm == null) return;
            j.DetachedForm.Close();                             // -> OnDetachedClosing
        }

        /// <summary>
        /// Janela solta largada por cima da grelha: volta para a grelha no sitio onde foi largada.
        /// </summary>
        void OnDetachedMoved(Janela j) {
            if (_closing || !j.Detached || !Visible || WindowState == FormWindowState.Minimized) return;
            Point p = Cursor.Position;
            Rectangle grid = tableLayoutPanel1.RectangleToScreen(tableLayoutPanel1.ClientRectangle);
            if (!grid.Contains(p)) return;                      // largada fora da janela principal: fica solta
            PushUndo();

            Janela target = tableLayoutPanel1.GetChildAtPoint(tableLayoutPanel1.PointToClient(p)) as Janela;
            if (target != null && target != j) {
                cam.Remove(j);
                int ti = cam.IndexOf(target);
                if (ti >= 0) {
                    if (string.IsNullOrEmpty(target.Text)) {    // espaco vazio: ocupa-o
                        cam.RemoveAt(ti);
                        target.Shutdown();
                    }
                    cam.Insert(ti, j);                          // fica nesta posicao; as outras andam uma casa
                }
                else {
                    // painel ja fora da lista (enchimento antigo): fica a seguir a ultima camara visivel
                    int last = cam.FindLastIndex(c => c.On && !c.Detached && !string.IsNullOrEmpty(c.Text));
                    cam.Insert(last + 1, j);
                }
            }
            ReattachCam(j);                                     // -> OnDetachedClosing -> DoGrid
            Funcs.SaveCfg(cam);
        }

        void OnDetachedClosing(Janela j) {
            Form f = j.DetachedForm;
            j.Detached = false;
            j.DetachedForm = null;
            j.Cursor = Cursors.Default;
            f?.Controls.Remove(j);                              // impede que o Close faca Dispose da camara
            if (_closing || IsDisposed) return;                 // app a fechar: nao refazer a grelha
            DoGrid(false, true);
            SetCamsMenu();
        }

        // ---- lembrar janelas soltas entre arranques: IPCams.win.cfg ----
        // cada linha: x|y|largura|altura|max ou normal|texto da camara (URL)
        const string WinCfg = "IPCams.win.cfg";

        void SaveDetached() {
            try {
                var lines = new List<string>();
                foreach (Janela c in cam) {
                    if (!c.Detached || c.DetachedForm == null) continue;
                    Form f = c.DetachedForm;
                    Rectangle b = f.WindowState == FormWindowState.Normal ? f.Bounds : f.RestoreBounds;
                    string st = f.WindowState == FormWindowState.Maximized ? "max" : "normal";
                    lines.Add(b.X + "|" + b.Y + "|" + b.Width + "|" + b.Height + "|" + st + "|" + c.Text);
                }
                System.IO.File.WriteAllLines(WinCfg, lines);
            }
            catch (Exception ex) {
                Debug.WriteLine("SaveDetached: " + ex.Message);
            }
        }

        void RestoreDetached() {
            if (!System.IO.File.Exists(WinCfg)) return;
            string[] lines;
            try { lines = System.IO.File.ReadAllLines(WinCfg); }
            catch { return; }

            foreach (string line in lines) {
                string[] p = line.Split(new[] { '|' }, 6);
                if (p.Length < 6) continue;
                int x, y, w, h;
                if (!int.TryParse(p[0], out x) || !int.TryParse(p[1], out y) ||
                    !int.TryParse(p[2], out w) || !int.TryParse(p[3], out h)) continue;

                string text = p[5];
                int i = cam.FindIndex(c => c.Text == text && c.On && !c.Detached);
                if (i < 0) continue;                            // camara apagada, desligada ou editada

                Rectangle b = new Rectangle(x, y, w, h);
                // monitor desligado/mudado: nao abrir fora do ecra
                if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(b))) b = Rectangle.Empty;
                DetachCam(i, b, p[4] == "max");
            }
        }

        // ---------------------------------------------------------------------
        // Ctrl+Z: desfazer a ultima alteracao a lista / grelha de camaras
        // ---------------------------------------------------------------------
        class CamState {
            public Janela J;
            public string Text;
            public bool On;
        }
        readonly List<List<CamState>> _undo = new List<List<CamState>>();
        const int MaxUndo = 30;

        void PushUndo() {
            _undo.Add(cam.Select(c => new CamState { J = c, Text = c.Text, On = c.On }).ToList());
            if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        }

        void Undo() {
            if (FullScreen) { FullScreen = false; DoGrid(); }
            if (_undo.Count == 0) { System.Media.SystemSounds.Beep.Play(); return; }
            List<CamState> snap = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);

            // camaras que nao existiam nesse momento: fecham
            var keep = new HashSet<Janela>(snap.Select(s => s.J));
            foreach (Janela c in cam.ToArray()) {
                if (keep.Contains(c)) continue;
                ReattachCam(c);
                c.Shutdown();
            }

            cam.Clear();
            foreach (CamState s in snap) {
                Janela j = s.J;
                bool textChanged = j.Text != s.Text;
                j.Text = s.Text;
                if (!s.On && j.On) {                 // estava desligada
                    ReattachCam(j);
                    j.On = false;
                    j.Shutdown();
                }
                else {
                    j.On = s.On;                     // ligada: o DoGrid faz o init se for preciso
                }
                if (textChanged && j.MediaPlayer != null) j.Restart(GrokCmd(j.Text));
                cam.Add(j);
            }

            DoGrid(false, true);
            SetCamsMenu();
            Funcs.SaveCfg(cam);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void AddCam(int i) {
            const string exemplo = "rtsp://user:pass@ipORnameOR[mac]:554/stream";
            string camRstp = exemplo;
            if (Tools.Funcs.ShowDialog(ref camRstp, "Add Camera") == DialogResult.OK) {
                camRstp = (camRstp ?? "").Trim();
                if (camRstp == "" || camRstp == exemplo) {   // vazio ou exemplo sem alterar
                    if (i == -1) System.Environment.Exit(0);
                    return;
                }
                Loadipcams.Add(camRstp);
            }
            else if (i == -1) System.Environment.Exit(0);
        }

        int cnt = 0; int stp = 0;
        private void VerificaCams(Object myObject, EventArgs myEventArgs) {
            cnt++;
            this.Text = titulo + " " + cnt + " (" + stp + ")"; 
            for (int i=0; i<cam.Count; i++) {
                if (cam[i].MediaPlayer != null) {
                    MediaPlayer mp = cam[i].MediaPlayer;

                    uint n = 0; uint w = 0; uint h = 0;
                    mp.Size(n, ref w, ref h); //Tamanho real do video  PING
                                              //if (cam[i].MediaPlayer.IsPlaying == false) {
                                              //if (w==0 && h == 0) { 

                    //System.Diagnostics.Debug.WriteLine(i + " " + mp.Time + " p" + mp.IsPlaying);
                    long T = mp.Time;
                    if (T == cam[i].Time) {
                        stp++;
                        System.Diagnostics.Debug.WriteLine("Player [" + i + "]  Parou - forca play");
                        cam[i].Restart(GrokCmd(cam[i].Text));
                    }
                    cam[i].Time = T;
                    

                    //if (mp.State == VLCState.Stopped) {
                    //    stp++;
                    //    System.Diagnostics.Debug.WriteLine("Player [" + i + "]  Parou - forca play");
                    //    cam[i].MediaPlayer.Dispose();
                    //    cam[i].MediaPlayer = null;
                    //    cam[i].init(GrokCmd(cam[i].Text));
                    //}                 

                }
                //mp.Dispose();
            }

        }

        private void MP_Error(object sender, EventArgs e, int i) {
            Console.Write("Evento MP ");
            if (cam.Count-1>i) {
                MediaPlayer mp = cam[i].MediaPlayer;

                if (mp.IsPlaying ==  true) { 
                }
            }

        }

        private void Form1_Resize(object sender, EventArgs e) {
            if (WindowState == FormWindowState.Minimized) return;
            if (FullScreen) { tableLayoutPanel1.PerformLayout(); return; }
            // so reconstroi a grelha se mudar o n. de linhas/colunas;
            // caso contrario o TableLayoutPanel (Dock=Fill, %) redimensiona as camaras
            DoGrid(false, false);
        }

        private void Form1_FormClosed(object sender, FormClosedEventArgs e) {
            Funcs.SaveCfg(cam);
        }

    }
}
