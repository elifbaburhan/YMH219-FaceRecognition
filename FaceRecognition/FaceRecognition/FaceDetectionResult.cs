using OpenCvSharp;

namespace FaceRecognition
{
    public class FaceDetectionResult
    {
        public Rect FaceRect { get; }
        public string Label { get; }
        public double Confidence { get; }

        public FaceDetectionResult(Rect faceRect, string label, double confidence)
        {
            FaceRect = faceRect;
            Label = string.IsNullOrWhiteSpace(label) ? "Bilinmeyen" : label;
            Confidence = confidence;
        }

        public string DisplayText => $"{Label} (%{Confidence:0.0})";
    }
}