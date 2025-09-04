using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

namespace MovingObjectServer
{
    public partial class Form1 : Form
    {
        
        private TcpListener _server;
        private readonly List<TcpClient> _clients = new List<TcpClient>();
        private readonly object _lock = new object();

  
        private Image _objectImage;
        private Point _objectPosition;
        private Point _movementDirection = new Point(5, 5); // Kecepatan dan arah gerak
        private System.Windows.Forms.Timer _animationTimer;

        public Form1()
        {
            InitializeComponent();
            this.DoubleBuffered = true;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // Inisialisasi gambar objek
            _objectImage = new Bitmap(50, 50);
            using (Graphics g = Graphics.FromImage(_objectImage))
            {
                g.FillEllipse(Brushes.Blue, 0, 0, 50, 50);
            }
            _objectPosition = new Point(100, 100);

            // Setup dan jalankan server pada thread terpisah
            StartServer();

            // Setup timer untuk animasi
            _animationTimer = new System.Windows.Forms.Timer();
            _animationTimer.Interval = 30; // ~33 FPS
            _animationTimer.Tick += AnimationTimer_Tick;
            _animationTimer.Start();

            this.Text = "Moving Object Server - Listening on 127.0.0.1:8989";
        }

        private void StartServer()
        {
            try
            {
                _server = new TcpListener(IPAddress.Any, 8989);
                _server.Start();

                // Thread untuk menerima koneksi client
                Thread listenerThread = new Thread(() =>
                {
                    while (true)
                    {
                        try
                        {
                            var client = _server.AcceptTcpClient();
                            lock (_lock)
                            {
                                _clients.Add(client);
                                Console.WriteLine("Client connected!");
                            }
                        }
                        catch (SocketException)
                        {
                            // Server dihentikan
                            break;
                        }
                    }
                });
                listenerThread.IsBackground = true;
                listenerThread.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to start server: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Exit();
            }
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            // Update posisi objek
            _objectPosition.X += _movementDirection.X;
            _objectPosition.Y += _movementDirection.Y;

            // Logika pantulan pada tepi form
            if (_objectPosition.X <= 0 || _objectPosition.X + _objectImage.Width >= this.ClientSize.Width)
            {
                _movementDirection.X = -_movementDirection.X;
            }
            if (_objectPosition.Y <= 0 || _objectPosition.Y + _objectImage.Height >= this.ClientSize.Height)
            {
                _movementDirection.Y = -_movementDirection.Y;
            }

            // Gambar ulang form untuk menampilkan objek di posisi baru
            this.Invalidate();

            // Kirim state terbaru ke semua client
            BroadcastState();
        }

        private void BroadcastState()
        {
            byte[] imageData;
            using (var ms = new MemoryStream())
            {
                _objectImage.Save(ms, ImageFormat.Png);
                imageData = ms.ToArray();
            }

            // Format paket data:
            // [Panjang Gambar (4 byte)] + [Data Gambar] + [Posisi X (4 byte)] + [Posisi Y (4 byte)]
            byte[] imageLength = BitConverter.GetBytes(imageData.Length);
            byte[] posX = BitConverter.GetBytes(_objectPosition.X);
            byte[] posY = BitConverter.GetBytes(_objectPosition.Y);

            // Gabungkan semua data menjadi satu paket
            byte[] packet = new byte[4 + imageData.Length + 4 + 4];
            Buffer.BlockCopy(imageLength, 0, packet, 0, 4);
            Buffer.BlockCopy(imageData, 0, packet, 4, imageData.Length);
            Buffer.BlockCopy(posX, 0, packet, 4 + imageData.Length, 4);
            Buffer.BlockCopy(posY, 0, packet, 4 + imageData.Length + 4, 4);

            lock (_lock)
            {
                // Hapus client yang sudah tidak terhubung
                List<TcpClient> disconnectedClients = new List<TcpClient>();
                foreach (var client in _clients)
                {
                    if (!client.Connected)
                    {
                        disconnectedClients.Add(client);
                        continue;
                    }

                    try
                    {
                        NetworkStream stream = client.GetStream();
                        stream.Write(packet, 0, packet.Length);
                    }
                    catch (Exception)
                    {
                        // Jika ada error saat mengirim, anggap client terputus
                        disconnectedClients.Add(client);
                    }
                }

                // Hapus semua client yang terputus dari daftar
                foreach (var client in disconnectedClients)
                {
                    _clients.Remove(client);
                    Console.WriteLine("Client disconnected.");
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Gambar objek pada posisi saat ini
            if (_objectImage != null)
            {
                e.Graphics.DrawImage(_objectImage, _objectPosition);
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            _server?.Stop();
            _animationTimer?.Stop();
        }
    }
}