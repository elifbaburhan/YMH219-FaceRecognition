using System;
using System.Collections.Generic;
using System.IO;
using OpenCvSharp;

namespace FaceRecognition
{
    public class FaceRecognitionService : IDisposable
    {
        private sealed class LocalSample
        {
            public string Label { get; init; } = "Bilinmeyen";
            public Mat GrayFace { get; init; } = new Mat();
            public Mat Histogram { get; init; } = new Mat();
        }

        private readonly CascadeClassifier _faceCascade;
        private readonly List<LocalSample> _samples = new List<LocalSample>();

        public bool IsCascadeLoaded { get; }
        public int SampleCount => _samples.Count;

        public FaceRecognitionService(string? cascadePath = null, string? samplesFolderPath = null)
        {
            string resolvedCascade = ResolveCascadePath(cascadePath);
            if (!string.IsNullOrWhiteSpace(resolvedCascade) && File.Exists(resolvedCascade))
            {
                _faceCascade = new CascadeClassifier(resolvedCascade);
                IsCascadeLoaded = !_faceCascade.Empty();
            }
            else
            {
                _faceCascade = new CascadeClassifier();
                IsCascadeLoaded = false;
            }

            LoadLocalSamples(samplesFolderPath);
        }

        private static string ResolveCascadePath(string? explicitPath)
        {
            if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
                return explicitPath;

            string baseDir = AppContext.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, "cascades", "haarcascade_frontalface_default.xml"),
                Path.Combine(baseDir, "haarcascade_frontalface_default.xml"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "cascades", "haarcascade_frontalface_default.xml")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "cascades", "haarcascade_frontalface_default.xml"))
            };

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            return candidates[0];
        }

        private void LoadLocalSamples(string? explicitSamplesDir)
        {
            string baseDir = AppContext.BaseDirectory;
            string[] candidates = explicitSamplesDir != null
                ? new[] { explicitSamplesDir }
                : new[]
                {
                    Path.Combine(baseDir, "samples"),
                    Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "samples")),
                    Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "samples"))
                };

            string? targetDir = null;
            foreach (string dir in candidates)
            {
                if (Directory.Exists(dir))
                {
                    targetDir = dir;
                    break;
                }
            }

            if (targetDir == null)
                return;

            string[] extensions = { "*.jpg", "*.jpeg", "*.png", "*.bmp" };
            var files = new List<string>();
            foreach (string ext in extensions)
            {
                files.AddRange(Directory.GetFiles(targetDir, ext, SearchOption.TopDirectoryOnly));
            }

            foreach (string file in files)
            {
                try
                {
                    using Mat img = Cv2.ImRead(file, ImreadModes.Color);
                    if (img.Empty())
                        continue;

                    using Mat gray = new Mat();
                    Cv2.CvtColor(img, gray, ColorConversionCodes.BGR2GRAY);
                    Cv2.EqualizeHist(gray, gray);

                    Mat faceCrop;
                    if (IsCascadeLoaded)
                    {
                        Rect[] detected = _faceCascade.DetectMultiScale(
                            gray,
                            1.15,
                            4,
                            HaarDetectionTypes.ScaleImage,
                            new OpenCvSharp.Size(40, 40));

                        if (detected.Length > 0)
                        {
                            Rect best = detected[0];
                            faceCrop = new Mat(gray, best);
                        }
                        else
                        {
                            faceCrop = gray.Clone();
                        }
                    }
                    else
                    {
                        faceCrop = gray.Clone();
                    }

                    using Mat resized = new Mat();
                    Cv2.Resize(faceCrop, resized, new OpenCvSharp.Size(100, 100));
                    faceCrop.Dispose();

                    Mat hist = ComputeNormalizedHistogram(resized);
                    string fileNameWithoutExt = Path.GetFileNameWithoutExtension(file);
                    string label = fileNameWithoutExt.Contains('_')
                        ? fileNameWithoutExt.Split('_')[0]
                        : fileNameWithoutExt;

                    _samples.Add(new LocalSample
                    {
                        Label = string.IsNullOrWhiteSpace(label) ? "Örnek" : label.Trim(),
                        GrayFace = resized.Clone(),
                        Histogram = hist
                    });
                }
                catch
                {
                    // Bozuk örnek görseller atlanır.
                }
            }
        }

        private static Mat ComputeNormalizedHistogram(Mat grayFace)
        {
            int[] histSize = { 32 };
            Rangef[] ranges = { new Rangef(0, 256) };
            Mat hist = new Mat();
            Cv2.CalcHist(new[] { grayFace }, new[] { 0 }, null, hist, 1, histSize, ranges);
            Cv2.Normalize(hist, hist, 0, 1, NormTypes.MinMax);
            return hist;
        }

        public List<FaceDetectionResult> DetectAndAnnotate(Mat frame, bool drawAnnotations = true)
        {
            var results = new List<FaceDetectionResult>();
            if (frame == null || frame.Empty())
                return results;

            if (!IsCascadeLoaded)
                throw new FileNotFoundException("haarcascade_frontalface_default.xml bulunamadı veya yüklenemedi. Lütfen 'cascades' klasörüne ekleyin.");

            using Mat gray = new Mat();
            Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
            Cv2.EqualizeHist(gray, gray);

            Rect[] faces = _faceCascade.DetectMultiScale(
                gray,
                scaleFactor: 1.15,
                minNeighbors: 5,
                flags: HaarDetectionTypes.ScaleImage,
                minSize: new OpenCvSharp.Size(50, 50));

            foreach (Rect rect in faces)
            {
                var (label, confidence) = MatchAgainstLocalSamples(gray, rect);
                var detection = new FaceDetectionResult(rect, label, confidence);
                results.Add(detection);

                if (drawAnnotations)
                {
                    Cv2.Rectangle(frame, rect, Scalar.LimeGreen, 2);

                    string caption = detection.DisplayText;
                    int baseLine;
                    OpenCvSharp.Size textSize = Cv2.GetTextSize(
                        caption,
                        HersheyFonts.HersheySimplex,
                        0.55,
                        1,
                        out baseLine);

                    int textY = Math.Max(rect.Y - 8, textSize.Height + 6);

                    Cv2.Rectangle(
                        frame,
                        new OpenCvSharp.Point(rect.X, textY - textSize.Height - 4),
                        new OpenCvSharp.Point(rect.X + textSize.Width + 6, textY + 2),
                        Scalar.LimeGreen,
                        -1);

                    Cv2.PutText(
                        frame,
                        caption,
                        new OpenCvSharp.Point(rect.X + 3, textY - 2),
                        HersheyFonts.HersheySimplex,
                        0.55,
                        Scalar.Black,
                        1);
                }
            }

            return results;
        }

        private (string Label, double Confidence) MatchAgainstLocalSamples(Mat grayFrame, Rect faceRect)
        {
            if (_samples.Count == 0)
            {
                return ("Bilinmeyen", 50.0);
            }

            using Mat candidate = new Mat(grayFrame, faceRect);
            using Mat resized = new Mat();
            Cv2.Resize(candidate, resized, new OpenCvSharp.Size(100, 100));
            using Mat candidateHist = ComputeNormalizedHistogram(resized);

            string bestLabel = "Bilinmeyen";
            double bestScore = -1.0;

            foreach (LocalSample sample in _samples)
            {
                double correlation = Cv2.CompareHist(sample.Histogram, candidateHist, HistCompMethods.Correl);
                double normalizedPercent = Math.Clamp((correlation + 1.0) * 50.0, 0.0, 100.0);
                if (normalizedPercent > bestScore)
                {
                    bestScore = normalizedPercent;
                    bestLabel = sample.Label;
                }
            }

            if (bestScore < 55.0)
            {
                return ("Bilinmeyen", Math.Max(15.0, bestScore));
            }

            return (bestLabel, bestScore);
        }

        public void Dispose()
        {
            foreach (LocalSample sample in _samples)
            {
                sample.GrayFace.Dispose();
                sample.Histogram.Dispose();
            }
            _samples.Clear();
            _faceCascade.Dispose();
        }
    }
}