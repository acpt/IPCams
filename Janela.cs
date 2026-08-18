using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;
using LibVLCSharp.Shared;

namespace IPCams {

    public partial class Janela : LibVLCSharp.WinForms.VideoView {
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

        public LibVLC _libvlc;
        public MediaPlayer _mediaPlayer;

        //public string Name;

        public void init(string url) {
            URL = url;
            this.Name = Guid.NewGuid().ToString();

            //if (url == "") return;
            _libvlc = new LibVLC();

            _mediaPlayer = new MediaPlayer(_libvlc);
            _mediaPlayer.EnableHardwareDecoding = true;
            //_mediaPlayer.
            //_mediaPlayer.EnableHardwareDecoding = true;  //problems
            _mediaPlayer.AspectRatio = "16:9";
            _mediaPlayer.EnableMouseInput = false;
            _mediaPlayer.EnableKeyInput = false;
            _mediaPlayer.EncounteredError += OnStreamError;
            _mediaPlayer.EndReached += OnStreamEnded;
            _mediaPlayer.Buffering += OnStreamBuffering;
            //_mediaPlayer.au//

            this.MediaPlayer = _mediaPlayer;
            try {
                //Uri _url = new Uri("http://google.com");
                //if ((URL ?? "") != "") { _url = new Uri(URL.Replace("#", "%23")); }
                if (url != "") {
                    try {
                        Uri _url = new Uri(URL.Replace("#", "%23"));
                        this.MediaPlayer.Play(new Media(_libvlc, _url));                    
                    }
                    catch (Exception e) {
                        this.MediaPlayer.SetMarqueeString(VideoMarqueeOption.Text, "SR: Erro no Url=" + e.ToString());
                    }
                    //Uri _url = new Uri(URL);
                }
                else {
                    this.MediaPlayer.Stop();
                }
            }
            catch (InvalidCastException e) {

            }
            this.MediaPlayer.SetMarqueeInt(VideoMarqueeOption.Enable, 1);
            this.MediaPlayer.SetMarqueeInt(VideoMarqueeOption.Size, 60);
            this.MediaPlayer.Scale = 0;  //no zoom ?
            this.MediaPlayer.Volume = 0; // muted by default
            s = 1;
            this.MediaPlayer.EncounteredError += HandleFailedPlayback;
            //MediaPlayer.UpdateViewpoint();
        }

        void HandleFailedPlayback(object sender, EventArgs e) {
            Console.WriteLine("erro" + e.ToString());
            Console.WriteLine("Media state " + _mediaPlayer.State);
        }


        private void OnStreamError(object sender, EventArgs e) {
            Console.WriteLine("ERRO R: " + URL + " stream encountered an error or stopped.");
            this.MediaPlayer.SetMarqueeString(VideoMarqueeOption.Text, "SR: " + e.ToString());
        }
        private void OnStreamEnded(object sender, EventArgs e) {
            Console.WriteLine("ERRO E:" + URL + " stream ended." + e.ToString());
            this.MediaPlayer.SetMarqueeString(VideoMarqueeOption.Text, "SE: " + e.ToString());
        }
        private void OnStreamBuffering(object sender, EventArgs e) {
            Console.WriteLine("B:" + URL + " stream buffering." + e.ToString());
            //this.MediaPlayer.SetMarqueeString(VideoMarqueeOption.Text, "SB: " + e.ToString());
        }



    }
}