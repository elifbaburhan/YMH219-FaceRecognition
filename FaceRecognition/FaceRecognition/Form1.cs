using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenCvSharp;

namespace FaceRecognition
{
    public partial class Form1 : Form
    {
        private readonly FaceRecognitionService _recognitionService;
        private VideoCapture? _capture;
        private CancellationTokenSource? _cameraCts;
        private bool _isCameraRunning;

        private PictureBox _pbPreview = null!;
        private Button _btnLoadImage = null!;
        private Button _btnStartCamera = null!;
        private Button _btnStopCamera = null!;
        private Label _lblStatus = null!;
        private ListBox _lstResults = null!;

        public Form1()
        {
            InitializeComponent();
            _recognitionService = new FaceRecognitionService();
            BuildUi();
            WireEvents();
            UpdateStatus();
        }

        private void BuildUi()
        {
            Text = "YMH219 - FaceRecognition (OpenCvSharp4)";
            ClientSize = new System.Drawing.Size(920, 560);
            MinimumSize = new System.Drawing.Size(800, 480);
            StartPosition = FormStartPosition.CenterScreen;

            _pbPreview = new PictureBox
            {
                Location = new System.Drawing.Point(14, 14),
                Size = new System.Drawing.Size(620, 460),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Black,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            var grpRight = new GroupBox
            {
                Text = "Tespit & Tanıma Sonuçları",
                Location = new System.Drawing.Point(646, 14),
                Size = new System.Drawing.Size(260, 460),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right
            };

            _lstResults = new ListBox
            {
                Location = new System.Drawing.Point(12, 24),
                Size = new System.Drawing.Size(236, 422),
                Font = new Font("Consolas", 9.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            grpRight.Controls.Add(_lstResults);

            _btnLoadImage = new Button
            {
                Text = "Dosyadan Görüntü Aç",
                Location = new System.Drawing.Point(14, 488),
                Size = new System.Drawing.Size(155, 36),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };

            _btnStartCamera = new Button
            {
                Text = "Kamerayı Başlat",
                Location = new System.Drawing.Point(177, 488),
                Size = new System.Drawing.Size(140, 36),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };

            _btnStopCamera = new Button
            {
                Text = "Kamerayı Durdur",
                Location = new System.Drawing.Point(325, 488),
                Size = new System.Drawing.Size(140, 36),
                Enabled = false,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };

            _lblStatus = new Label
            {
                Text = "Durum: Hazır",
                Location = new System.Drawing.Point(478, 496),
                Size = new System.Drawing.Size(428, 24),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.Navy,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            Controls.AddRange(new Control[]
            {
                _pbPreview,
                grpRight,
                _btnLoadImage,
                _btnStartCamera,
                _btnStopCamera,
                _lblStatus
            });
        }

        private void WireEvents()
        {
            _btnLoadImage.Click += (_, _) => LoadImageFromFile();
            _btnStartCamera.Click += async (_, _) => await StartCameraAsync();
            _btnStopCamera.Click += (_, _) => StopCamera();

            FormClosing += (_, _) =>
            {
                StopCamera();
                _recognitionService.Dispose();
                Image? current = _pbPreview.Image;
                _pbPreview.Image = null;
                current?.Dispose();
            };
        }

        private void LoadImageFromFile()
        {
            StopCamera();

            using var dialog = new OpenFileDialog
            {
                Title = "Yüz Tespiti İçin Görsel Seçin",
                Filter = "Görsel Dosyaları (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|Tüm Dosyalar (*.*)|*.*"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                using Mat frame = Cv2.ImRead(dialog.FileName, ImreadModes.Color);
                if (frame.Empty())
                {
                    MessageBox.Show("Seçilen görüntü okunamadı.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                List<FaceDetectionResult> faces = _recognitionService.DetectAndAnnotate(frame, drawAnnotations: true);
                Bitmap bitmap = MatToBitmap(frame);
                ReplacePreviewImage(bitmap);
                DisplayDetections(faces);
                _lblStatus.Text = $"Dosya işlendi: {faces.Count} yüz tespit edildi ({_recognitionService.SampleCount} yerel örnek).";
                _lblStatus.ForeColor = Color.ForestGreen;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Görüntü işleme hatası: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _lblStatus.Text = $"Hata: {ex.Message}";
                _lblStatus.ForeColor = Color.Firebrick;
            }
        }

        private async Task StartCameraAsync()
        {
            if (_isCameraRunning)
                return;

            try
            {
                _capture = new VideoCapture(0);
                if (!_capture.IsOpened())
                {
                    _capture.Dispose();
                    _capture = null;
                    MessageBox.Show(
                        "Kamera (cihaz 0) açılamadı. Dosyadan görüntü açmayı deneyebilir veya kamera bağlantısını kontrol edebilirsiniz.",
                        "Kamera Uyarısı",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    _lblStatus.Text = "Kamera açılamadı (Dosya modunu kullanabilirsiniz).";
                    _lblStatus.ForeColor = Color.Firebrick;
                    return;
                }

                _isCameraRunning = true;
                _btnStartCamera.Enabled = false;
                _btnStopCamera.Enabled = true;
                _cameraCts = new CancellationTokenSource();
                _lblStatus.Text = "Kamera aktif — Yüz tespiti çalışıyor...";
                _lblStatus.ForeColor = Color.ForestGreen;

                await Task.Run(() => CameraLoop(_cameraCts.Token));
            }
            catch (Exception ex)
            {
                StopCamera();
                MessageBox.Show($"Kamera başlatılırken hata oluştu: {ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CameraLoop(CancellationToken token)
        {
            using var frame = new Mat();
            while (!token.IsCancellationRequested && _capture != null && _capture.IsOpened())
            {
                try
                {
                    if (!_capture.Read(frame) || frame.Empty())
                    {
                        Thread.Sleep(30);
                        continue;
                    }

                    List<FaceDetectionResult> faces = _recognitionService.DetectAndAnnotate(frame, drawAnnotations: true);
                    Bitmap bitmap = MatToBitmap(frame);

                    if (IsDisposed || Disposing || token.IsCancellationRequested)
                    {
                        bitmap.Dispose();
                        break;
                    }

                    BeginInvoke(() =>
                    {
                        if (IsDisposed || Disposing)
                        {
                            bitmap.Dispose();
                            return;
                        }

                        ReplacePreviewImage(bitmap);
                        DisplayDetections(faces);
                        _lblStatus.Text = $"Kamera Aktif | Tespit edilen yüz: {faces.Count} | Örnek: {_recognitionService.SampleCount}";
                    });

                    Thread.Sleep(30);
                }
                catch
                {
                    break;
                }
            }
        }

        private void StopCamera()
        {
            _isCameraRunning = false;

            try
            {
                _cameraCts?.Cancel();
            }
            catch
            {
                // Yoksayılır.
            }

            _cameraCts?.Dispose();
            _cameraCts = null;

            try
            {
                _capture?.Release();
                _capture?.Dispose();
            }
            catch
            {
                // Yoksayılır.
            }

            _capture = null;

            if (!IsDisposed && !Disposing)
            {
                _btnStartCamera.Enabled = true;
                _btnStopCamera.Enabled = false;
                UpdateStatus();
            }
        }

        private static Bitmap MatToBitmap(Mat mat)
        {
            Cv2.ImEncode(".bmp", mat, out byte[] buffer);
            using var ms = new MemoryStream(buffer);
            using var temp = new Bitmap(ms);
            return new Bitmap(temp);
        }

        private void DisplayDetections(IReadOnlyList<FaceDetectionResult> faces)
        {
            _lstResults.Items.Clear();
            if (faces.Count == 0)
            {
                _lstResults.Items.Add("Yüz tespit edilemedi.");
                return;
            }

            for (int i = 0; i < faces.Count; i++)
            {
                FaceDetectionResult f = faces[i];
                _lstResults.Items.Add($"#{i + 1}: {f.DisplayText} [{f.FaceRect.X},{f.FaceRect.Y} {f.FaceRect.Width}x{f.FaceRect.Height}]");
            }
        }

        private void ReplacePreviewImage(Bitmap newBitmap)
        {
            Image? old = _pbPreview.Image;
            _pbPreview.Image = newBitmap;
            old?.Dispose();
        }

        private void UpdateStatus()
        {
            string cascadeInfo = _recognitionService.IsCascadeLoaded ? "Cascade Hazır" : "Cascade Eksik!";
            _lblStatus.Text = $"Durum: Hazır ({cascadeInfo}, {_recognitionService.SampleCount} yerel örnek)";
            _lblStatus.ForeColor = _recognitionService.IsCascadeLoaded ? Color.Navy : Color.Firebrick;
        }
    }
}