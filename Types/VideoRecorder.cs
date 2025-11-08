using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using uGIF; // use your new encoder
using UnityEngine;

namespace GPhys.Types
{
    public class VideoRecorder : MonoBehaviour
    {
        public Camera TargetCamera;
        public string OutputPath = "recordings/";
        public string FileName = "recording";
        public int Width = 400;
        public int Height = 300;
        public int FrameRate = 10;
        public bool UseBilinearScaling = true;
        public int Downscale = 0;
        public float CaptureTime = 10f;

        private bool _isRecording;
        private float _nextFrameTime;
        private float _frameInterval;
        private List<Texture2D> _frames = new List<Texture2D>();
        private CaptureToGIF _gifEncoder;

        private void Start()
        {
            if (!Directory.Exists(OutputPath))
                Directory.CreateDirectory(OutputPath);

            _gifEncoder = gameObject.AddComponent<CaptureToGIF>();
            _gifEncoder.frameRate = FrameRate;
            _gifEncoder.useBilinearScaling = UseBilinearScaling;
            _gifEncoder.downscale = Downscale;
            _gifEncoder.captureTime = CaptureTime;
            if (TargetCamera == null)
                TargetCamera = this.gameObject.GetComponent<Camera>();

            TargetCamera.pixelRect = new Rect(0, 0, Width, Height);
        }

        public void StartRecording()
        {
            if (_isRecording) return;
            _isRecording = true;
            _frameInterval = 1f / FrameRate;
            _frames.Clear();
            Debug.Log("Recording started.");
        }

        public void StopRecording()
        {
            if (!_isRecording) return;
            _isRecording = false;

            string path = Path.Combine(OutputPath, $"{FileName}_{DateTime.Now:yyyyMMdd_HHmmss}.gif");
            EncodeGifAsync(path, _frames.ToArray());
            Debug.Log("Recording stopped.");
        }

        private void LateUpdate()
        {
            if (!_isRecording) return;
            if (Time.time >= _nextFrameTime)
            {
                int captureWidth = Mathf.RoundToInt(TargetCamera.pixelWidth / (float)Downscale);
                int captureHeight = Mathf.RoundToInt(TargetCamera.pixelHeight / (float)Downscale);

                var rt = RenderTexture.GetTemporary(captureWidth, captureHeight, 24, RenderTextureFormat.ARGB32);
                TargetCamera.targetTexture = rt;
                TargetCamera.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(captureWidth, captureHeight, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
                tex.Apply();

                _frames.Add(tex);

                TargetCamera.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);

                _nextFrameTime = Time.time + _frameInterval;
            }
        }

        private void EncodeGifAsync(string outputPath, Texture2D[] frames)
        {
            Task.Run(() =>
            {
                try
                {
                    List<Image> gifFrames = new List<Image>();
                    foreach (var t in frames)
                        gifFrames.Add(new Image(t));

                    using (var stream = new MemoryStream())
                    {
                        var encoder = new GIFEncoder
                        {
                            useGlobalColorTable = true,
                            repeat = 0,
                            FPS = FrameRate,
                            transparent = new Color32(255, 0, 255, 255),
                            dispose = 1
                        };

                        encoder.Start(stream);
                        foreach (var f in gifFrames)
                        {
                            if (Downscale != 1)
                            {
                                if (UseBilinearScaling)
                                    f.ResizeBilinear(f.width / Downscale, f.height / Downscale);
                                else
                                    f.Resize(Downscale);
                            }

                            f.Flip();
                            encoder.AddFrame(f);
                        }

                        encoder.Finish();
                        File.WriteAllBytes(outputPath, stream.ToArray());
                    }

                    Debug.Log($"GIF saved to {outputPath}");
                }
                catch (Exception ex)
                {
                    Debug.LogError("GIF encode failed: " + ex);
                }
            });
        }
    }
}