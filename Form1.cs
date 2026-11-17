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
        public Form1() {
            InitializeComponent();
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
            if (camToolStripMenuItem.Count > 0) {
                // casp de rechamada tem de limpar o antigo
                for (int ii = 0; ii < cam.Count + (delta == -1 ? 1 : 0); ii++) {
                    try {
                        contextMenuStrip1.Items.Remove(camToolStripMenuItem[ii]);
                    }
                    catch { }
                }
                camToolStripMenuItem.Clear();
            }

            for (int i = 0; i < cam.Count; i++) {
                
                camToolStripMenuItem.Add(new System.Windows.Forms.ToolStripMenuItem());

                camToolStripMenuItem[i].Name = "moveDownToolStripMenuItem";
                camToolStripMenuItem[i].Size = new System.Drawing.Size(180, 22);
                camToolStripMenuItem[i].Text = CamItemText(i, cam[i]);

                contextMenuStrip1.Items.Add(camToolStripMenuItem[i]);
            }

        }
        public static string CamItemText(int i, Janela j) {
            return "Camera " + (i + 1) + " " + (j.On ? "on" : "off") + "  " + GetDom(j.Text);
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

        private void Form1_Closing(object sender, FormClosingEventArgs e) {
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

        private void videoView_MouseMove(object sender, System.Windows.Forms.MouseEventArgs e) {
            if (FullScreen) return;
            if (MouseDown) {
                this.Cursor = Cursors.SizeAll;
            }
        }
        private void videoView_MouseUp(object sender, System.Windows.Forms.MouseEventArgs e) {
            if (FullScreen) return;
            this.Cursor = Cursors.Default;
            MouseDown = false;
            Janela j = (Janela)sender;
            int i = cam.FindIndex(c => c.Name == j.Name);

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
            if (FullScreen) return;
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
            string camera = cm.SourceControl.Name;
            int i = cam.FindIndex(c => c.Name == camera);

            contextMenuStrip1.Hide();
            if (FullScreen) return;
            //camToolStripMenuItem[i].BackColor = Color.Brown;


            string camRstp = "";
            switch (e.ClickedItem.Text) {
            case "Add Cam":
                camRstp = "rtsp://";
                if (Tools.Funcs.ShowDialog(ref camRstp, "Add Camera") == DialogResult.OK) {
                    camRstp = (camRstp ?? "").Trim();
                    if (camRstp == "" || camRstp == "rtsp://") break;   // nada escrito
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
                    cam[i].Shutdown();
                    cam.Remove(cam[i]);
                    DoGrid(false, true);   // nao reinicia as outras camaras
                    SetCamsMenu();
                }
            break;
            case "Edit Cam":
                camRstp = cam[i].Text;
                if (Tools.Funcs.ShowDialog(ref camRstp, "Edit") == DialogResult.OK) {
                    cam[i].Text = camRstp;
                    cam[i].Restart(GrokCmd(camRstp));
                    //DoGrid(true);
                    Tools.Funcs.SaveCfg(cam);
                }
                break;
            case "Move Up":
                cam[i].MediaPlayer.EnableHardwareDecoding = true;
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
                cam[i].MediaPlayer.EnableHardwareDecoding = false;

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
            case "Off":
                cam[i].On = false;
                if (cam[i].Text == "") {
                    cam[i].Shutdown();
                    cam.RemoveAt(i);
                    DoGrid(false, true);
                    SetCamsMenu();
                }
                else {
                    cam[i].Shutdown();   // camara desligada deixa de receber o stream
                    camToolStripMenuItem[i].Text = CamItemText(i, cam[i]);
                    DoGrid(false, true);
                }
                break;
            default:
                if (e.ClickedItem.Text.Substring(0,6)=="Camera") {
                    int c = Convert.ToInt16(e.ClickedItem.Text.Substring(6, 3))-1;
                    cam[c].On = !cam[c].On;
                    if (!cam[c].On) cam[c].Shutdown();   // ao ligar, o DoGrid faz o init
                    camToolStripMenuItem[c].Text = CamItemText(c, cam[c]);
                    DoGrid(false, true);
                }
                break;
            }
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
