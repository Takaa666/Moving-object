using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

namespace MovingObjectClient
{
    public partial class Form1 : Form
    {
        private TcpClient _client;
        private NetworkStream _stream;
        private Thread _receiveThread;

        // Komponen untuk menampilkan objek
        private Image _receivedImage;
        private Point _receivedPosition;
        private readonly object _lock = new object();

        public Form1()
        {
            InitializeComponent();
            this.DoubleBuffered = true;
            this.Text = "Moving Object Client";
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            ConnectToServer();
        }

        private void ConnectToServer()
        {
            try
            {
                _client = new TcpClient();
                // Ganti "127.0.0.1" dengan IP address server jika berbeda
                _client.Connect("127.0.0.1", 8989);
                _stream = _client.GetStream();

                _receiveThread = new Thread(ReceiveData);
                _receiveThread.IsBackground = true;
                _receiveThread.Start();
                this.Text = "Moving Object Client - Connected";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not connect to server: {ex.Message}", "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.Text = "Moving Object Client - Disconnected";
            }
        }

        private void ReceiveData()
        {
            byte[] imageLenBytes = new byte[4];

            while (_client != null && _client.Connected)
            {
                try
                {
                    // 1. Baca panjang data gambar (4 byte)
                    int bytesRead = _stream.Read(imageLenBytes, 0, 4);
                    if (bytesRead == 0) break; // Koneksi terputus
                    int imageLength = BitConverter.ToInt32(imageLenBytes, 0);

                    // 2. Baca data gambar sesuai panjangnya
                    byte[] imageData = new byte[imageLength];
                    int totalBytesRead = 0;
                    while (totalBytesRead < imageLength)
                    {
                        totalBytesRead += _stream.Read(imageData, totalBytesRead, imageLength - totalBytesRead);
                    }

                    // 3. Baca posisi X dan Y (masing-masing 4 byte)
                    byte[] posBytes = new byte[8];
                    _stream.Read(posBytes, 0, 8);
                    int posX = BitConverter.ToInt32(posBytes, 0);
                    int posY = BitConverter.ToInt32(posBytes, 4);

                    // Update data gambar dan posisi
                    using (var ms = new MemoryStream(imageData))
                    {
                        lock (_lock)
                        {
                            _receivedImage = Image.FromStream(ms);
                            _receivedPosition = new Point(posX, posY);
                        }
                    }

                    // Minta UI thread untuk menggambar ulang form
                    this.Invalidate();
                }
                catch (Exception)
                {
                    // Server terputus
                    break;
                }
            }

            // Jika loop berhenti, koneksi terputus
            if (!this.IsDisposed)
            {
                this.Invoke((Action)(() => this.Text = "Moving Object Client - Disconnected"));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            lock (_lock)
            {
                // Gambar objek yang diterima dari server
                if (_receivedImage != null)
                {
                    e.Graphics.DrawImage(_receivedImage, _receivedPosition);
                }
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            _receiveThread?.Abort();
            _stream?.Close();
            _client?.Close();
        }
    }
}
